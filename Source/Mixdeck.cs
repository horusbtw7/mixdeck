using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Reflection;
using System.Xml.Serialization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Interop;
using Microsoft.Win32;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Mixdeck {
partial class App {
    static readonly string Home=AppDomain.CurrentDomain.BaseDirectory;
    static string data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Mixdeck");
    string db=Path.Combine(data,"library.xml");
    string temp=Path.Combine(data,"Preview");
    Window w;
    Library lib;
    Channel cur;
    ListBox folders,rows;
    Canvas wave;
    TextBox search;
    bool loading,queue,active,playing,opened;
    CancellationTokenSource cancel;
    List<Part> plan=new List<Part>();
    MediaPlayer player=new MediaPlayer();
    DispatcherTimer timer=new DispatcherTimer();
    double[] peaks;
    string ready;
    long position;
    long length {get{return plan.Count==0?0:plan.Last().Start+plan.Last().Length;}}
    static string[] fields={"Minutes","Seconds","Extra","Count","Fade","Level"};
    static string[] switches={"Match","Repeat"};
    static string[] types=".mp3 .wav .flac .m4a .ogg .opus .aac .aiff .aif .wma .mp2 .alac .mka .weba .caf .ac3 .oga .wv .ape .webm .mp4".Split(' ');
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int val,int size);
    static void Titlebar(Window win) {
        win.SourceInitialized+=(s,e)=>{int yes=1;DwmSetWindowAttribute(new WindowInteropHelper(win).Handle,20,ref yes,4);};
    }
    [STAThread] static void Main(string[] args) {
        bool first;
#if TEST
        data=Path.Combine(Home,"Tests","Sandbox");
#endif
        using(var instance=new Mutex(true,"Local\\MixdeckAudio_"+data.GetHashCode(),out first)) {
            if(!first){MessageBox.Show("Mixdeck is already open.","Mixdeck");return;}
            try {
                Directory.CreateDirectory(data);
                var application=new Application();
                var app=new App();
                app.Init();
#if TEST
                app.w.ContentRendered+=async delegate {await app.Test();};
#endif
                application.Run(app.w);
            } catch(Exception ex) {
                try{File.WriteAllText(Path.Combine(data,"error.log"),ex.ToString());}catch{}
#if !TEST
                MessageBox.Show(ex.Message+"\n\nDetails in "+data,"Mixdeck");
#endif
                Environment.ExitCode=1;
            }
        }
    }
    T Get<T>(string id) where T:class {return (T)w.FindName(id);}
    TextBlock T(string id){return Get<TextBlock>(id);}
    TextBox X(string id){return Get<TextBox>(id);}
    Button B(string id){return Get<Button>(id);}
    CheckBox C(string id){return Get<CheckBox>(id);}
    void Show(string name,bool show){Get<UIElement>(name).Visibility=show?Visibility.Visible:Visibility.Collapsed;}
    static Brush Color(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
    static void DeleteFile(string path){try{if(path!=null)File.Delete(path);}catch{}}
    void Init() {
        using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml")) w=(Window)XamlReader.Load(src);
        Titlebar(w);
        Get<Image>("Art").Source=Disc();
        w.SizeChanged+=delegate{Get<Image>("Art").Height=Math.Min(176,Math.Max(105,(w.ActualHeight-396)*0.50));};
        w.Width=Math.Min(w.Width,SystemParameters.WorkArea.Width);
        w.Height=Math.Min(w.Height,SystemParameters.WorkArea.Height);
        Directory.CreateDirectory(temp);
        foreach(var f in Directory.GetFiles(temp,"mix-*.wav")) DeleteFile(f);
        folders=Get<ListBox>("Folders");rows=Get<ListBox>("Rows");search=X("Search");wave=Get<Canvas>("Wave");
        lib=new Library();
        if(File.Exists(db)) {
            try {lib=Load(db);}
            catch {
                if(!File.Exists(db+".bak"))throw;
                lib=Load(db+".bak");
                File.Move(db,db+".broken-"+DateTime.Now.Ticks);
            }
        } else if(File.Exists(db+".bak")) lib=Load(db+".bak");
        if(lib.Folders.Count==0) {
            lib.Folders.Add(new Channel{Name="Ravieffs"});
            lib.Folders.Add(new Channel{Name="Horusbtw"});
        }
        folders.SelectionChanged+=delegate {if(!loading && folders.SelectedIndex>=0) Select(folders.SelectedIndex);};
        B("NewFolder").Click+=delegate {Folder(false);};
        B("Manage").Click+=delegate {FolderMenu(cur,B("Manage"));};
        folders.AddHandler(Button.ClickEvent,new RoutedEventHandler((sender,e)=>{
            var button=e.OriginalSource as Button;
            if(button==null || (string)button.Tag!="FolderActions")return;
            int i=folders.Items.IndexOf(button.DataContext);
            if(i>=0)FolderMenu(lib.Folders[i],button);
            e.Handled=true;
        }));
        folders.PreviewMouseRightButtonDown+=(sender,e)=>{
            var row=ItemsControl.ContainerFromElement(folders,e.OriginalSource as DependencyObject) as ListBoxItem;
            if(row==null)return;
            int i=folders.ItemContainerGenerator.IndexFromContainer(row);
            if(i>=0)FolderMenu(lib.Folders[i],row);
            e.Handled=true;
        };
        folders.PreviewKeyDown+=(sender,e)=>{
            if(e.Key==Key.F2){e.Handled=true;Folder(true,cur);}
            if(e.Key==Key.Delete){e.Handled=true;DeleteFolder(cur);}
        };
        B("Help").Click+=delegate {ToggleGuide();};
        B("CloseGuide").Click+=delegate {SetGuide(false);};
        for(int i=0;i<4;i++) {
            int page=i;
            B("GuideTab"+i).Click+=delegate {GuidePage(page);};
        }
        w.PreviewKeyDown+=(s,e)=>{
            if(active)return;
            if(e.Key==Key.F1 || (e.Key==Key.Escape && GuideOpen)) {
                if(!e.IsRepeat)ToggleGuide();
                e.Handled=true;
            }
        };
        Wire();
    }
    bool GuideOpen {get{return Get<Grid>("Guide").Visibility==Visibility.Visible;}}
    void ToggleGuide() { SetGuide(!GuideOpen); }
    void SetGuide(bool open) {
        if(GuideOpen==open)return;
        Show("TrackPane",!open);
        Show("Guide",open);
        B("Help").Foreground=Color(open?"#F1F2F3":"#AAAFB2");
        B("Help").Background=open?Color("#2B2E31"):Brushes.Transparent;
        if(open) {
            GuidePage(0);
            B("CloseGuide").Focus();
        } else B("Help").Focus();
    }
    void GuidePage(int selected) {
        for(int i=0;i<4;i++) {
            bool current=i==selected;
            Show("GuidePage"+i,current);
            var tab=B("GuideTab"+i);
            tab.BorderBrush=current?Color("#E1E4E6"):Brushes.Transparent;
            tab.Foreground=Color(current?"#F1F2F3":"#999EA1");
        }
        Get<ScrollViewer>("GuideScroll").ScrollToTop();
    }
    ContextMenu FolderMenu(Channel target, FrameworkElement owner) {
        var menu=new ContextMenu();
        var rename=new MenuItem{Header="Rename folder"};
        rename.Click+=delegate{Folder(true,target);};
        var remove=new MenuItem{Header="Delete folder"};
        remove.Click+=delegate{DeleteFolder(target);};
        menu.Items.Add(rename);menu.Items.Add(remove);
        Popup(menu,owner);
        return menu;
    }
    void Popup(ContextMenu menu,FrameworkElement owner) {
        menu.Style=(Style)w.FindResource("context");
        foreach(MenuItem item in menu.Items)item.Style=(Style)w.FindResource("choice");
        menu.PlacementTarget=owner;
        menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen=true;
    }
    void DeleteFolder(Channel target) {
        if(!Confirm("Delete “"+target.Name+"” and its "+target.Songs.Count+" entries from Mixdeck? Your original files will stay on disk."))return;
        RemoveChannel(target);
    }
    void RemoveChannel(Channel target) {
        if(!lib.Folders.Remove(target))return;
        if(lib.Folders.Count==0)lib.Folders.Add(new Channel{Name="Library"});
        if(target==cur)Select(Math.Min(lib.Selected,lib.Folders.Count-1));
        else {lib.Selected=lib.Folders.IndexOf(cur);Side();}
        Persist();
    }
    void Wire() {
        B("Import").Click+=delegate{Browse();}; B("Browse").Click+=delegate {if(queue)Generate();else Browse();};
        B("Directory").Click+=async delegate {
            using(var d=new System.Windows.Forms.FolderBrowserDialog{Description="Add music from this folder and all subfolders",ShowNewFolderButton=false}) {
                if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK) await Import(new[]{d.SelectedPath},false);
            }
        };
        w.PreviewDragOver+=(s,e)=>{e.Effects=!active && e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;Show("DropHint",e.Effects==DragDropEffects.Copy);e.Handled=true;};
        w.PreviewDragLeave+=delegate {Show("DropHint",false);};
        w.PreviewDrop+=async(s,e)=>{Show("DropHint",false);e.Handled=true;if(!active&&e.Data.GetDataPresent(DataFormats.FileDrop))await Import((string[])e.Data.GetData(DataFormats.FileDrop),false);};
        B("Refresh").Click+=async delegate {await Import(cur.Songs.Select(a=>a.FileName).ToArray(),true);};
        B("Remove").Click+=delegate {Remove();};
        rows.KeyDown+=async(s,e)=>{
            if(e.Key==Key.Delete)Remove();
            if(e.Key==Key.Enter && rows.SelectedItem is Song){e.Handled=true;await Listen((Song)rows.SelectedItem);}
        };
        rows.SelectionChanged+=delegate { B("Remove").IsEnabled=rows.SelectedItems.Count>0; };
        rows.MouseDoubleClick+=async(s,e)=>{
            if(rows.SelectedItem==null || ItemsControl.ContainerFromElement(rows,e.OriginalSource as DependencyObject)==null)return;
            if(queue){var part=rows.SelectedItem as Part;if(part!=null){Seek(part.Start);if(!playing)await Play();}}
            else {
                var song=rows.SelectedItem as Song;
                if(song!=null)await Listen(song);
            }
        };
        B("LibraryTab").Click+=delegate{Tab(false);}; B("QueueTab").Click+=delegate{Tab(true);};
        search.TextChanged+=delegate{Display();};
        foreach(var id in fields) {
            var input=X(id);
            input.TextChanged+=delegate{Changed();};
            input.GotKeyboardFocus+=delegate {input.SelectAll();};
            input.PreviewMouseLeftButtonDown+=(s,e)=>{if(!input.IsKeyboardFocusWithin){e.Handled=true;input.Focus();}};
        }
        X("Seconds").LostKeyboardFocus+=delegate {PadSeconds();};
        rows.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((s,e)=>{
            var view=e.OriginalSource as ScrollViewer;
            if(view!=null)Get<Grid>("Headers").Margin=new Thickness(22,0,20+(view.ComputedVerticalScrollBarVisibility==Visibility.Visible?SystemParameters.VerticalScrollBarWidth:0),0);
        }));
        foreach(var id in switches){ C(id).Checked+=delegate{Changed();};C(id).Unchecked+=delegate{Changed();};}
        B("Generate").Click+=delegate{Generate();};
        B("Play").Click+=async delegate {await Play();};
        B("Save").Click+=async delegate {await Export();};
        B("Options").Click+=delegate {
            var m=new ContextMenu();
            var check=new MenuItem{Header="Save a timestamped tracklist (.txt)",IsCheckable=true,IsChecked=lib.Cue};
            check.Click+=delegate {lib.Cue=check.IsChecked;Persist();}; m.Items.Add(check);
            var open=new MenuItem{Header="Open last export folder",IsEnabled=Directory.Exists(lib.Output)};
            open.Click+=delegate{Process.Start("explorer.exe","\""+lib.Output+"\"");}; m.Items.Add(open);
            Popup(m,B("Options"));
        };
        B("Cancel").Click+=delegate{if(cancel!=null)cancel.Cancel();};
        wave.SizeChanged+=delegate {Paint();};
        wave.MouseLeftButtonDown+=(s,e)=>{if(playbackLength>0)Seek((long)(playbackLength*e.GetPosition(wave).X/wave.ActualWidth));};
        player.MediaOpened+=delegate{opened=true;player.Position=TimeSpan.FromSeconds((double)position/Audio.Hz);if(playing)player.Play();};
        player.MediaEnded+=delegate {playing=false;player.Pause();Seek(0);};
        player.MediaFailed+=(s,e)=>{playing=false;opened=false;UpdatePlayer();Info("Windows could not play this preview. You can still export the WAV.\n"+e.ErrorException.Message);};
        timer.Interval=TimeSpan.FromMilliseconds(120);
        timer.Tick+=delegate{if(playing&&opened){position=(long)(player.Position.TotalSeconds*Audio.Hz);UpdatePlayer();}};
        timer.Start();
        w.Closing+=(s,e)=>{if(active){cancel.Cancel();e.Cancel=true;return;}timer.Stop();Reset();Persist();};
        Select(Math.Max(0,Math.Min(lib.Selected,lib.Folders.Count-1)));
    }
    Library Load(string file) {
        using(var s=File.OpenRead(file))return (Library)new XmlSerializer(typeof(Library)).Deserialize(s);
    }
    void Persist() {
        try {
            using(var s=File.Create(db+".new"))new XmlSerializer(typeof(Library)).Serialize(s,lib);
            if(File.Exists(db))File.Replace(db+".new",db,db+".bak");else File.Move(db+".new",db);
        } catch(Exception ex){Info("Could not save your library.\n"+ex.Message);}
    }
    void Info(string msg){MessageBox.Show(w,msg,"Mixdeck",MessageBoxButton.OK,MessageBoxImage.Information);}
    bool Confirm(string msg){return MessageBox.Show(w,msg,"Mixdeck",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
    void Folder(bool rename,Channel target=null) {
        var dialog=new Window{Title=rename?"Rename folder":"New folder",Owner=w,ResizeMode=ResizeMode.NoResize,Width=370,Height=176,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Color("#171819"),Foreground=Brushes.White,FontSize=14};
        Titlebar(dialog);
        var body=new StackPanel{Margin=new Thickness(20)};
        var edit=new TextBox{Text=rename?target.Name:"",MaxLength=60,Style=(Style)w.FindResource(typeof(TextBox))};
        var ok=new Button{Content=rename?"Save name":"Create folder",IsDefault=true,Style=(Style)w.FindResource("main"),Margin=new Thickness(0,15,0,0)};
        body.Children.Add(edit);body.Children.Add(ok);dialog.Content=body;
        ok.Click+=delegate {
            if(edit.Text.Trim()=="" || lib.Folders.Any(a=>(!rename||a!=target)&&string.Equals(a.Name,edit.Text.Trim(),StringComparison.OrdinalIgnoreCase))) {MessageBox.Show(dialog,"Enter a unique folder name.");return;}
            dialog.DialogResult=true;
        };
        dialog.Loaded+=delegate{edit.Focus();edit.SelectAll();};
        if(dialog.ShowDialog()!=true)return;
        if(rename){RenameChannel(target,edit.Text.Trim());}
        else {lib.Folders.Add(new Channel{Name=edit.Text.Trim()});Select(lib.Folders.Count-1);}
        Persist();
    }
    void RenameChannel(Channel target,string name) {
        target.Name=name;Side();UpdatePlayer();
    }
    void PadSeconds() {
        int value;
        if(!int.TryParse(X("Seconds").Text,out value)||value<0||value>59)return;
        bool wasLoading=loading;loading=true;
        X("Seconds").Text=value.ToString("00");loading=wasLoading;
    }
    void Select(int index) {
        loading=true;
        lib.Selected=index;cur=lib.Folders[index];
        foreach(var id in fields)X(id).Text=(string)typeof(Channel).GetField(id).GetValue(cur);
        foreach(var id in switches)C(id).IsChecked=(bool)typeof(Channel).GetField(id).GetValue(cur);
        PadSeconds();loading=false;Side();Changed();Tab(false);
    }
    void Side() {
        loading=true;
        folders.ItemsSource=lib.Folders.Select((a,i)=>new{Label=a.Name,Number=a.Songs.Count}).ToList();
        folders.SelectedIndex=lib.Selected;folders.ScrollIntoView(folders.SelectedItem);
        loading=false;
        T("DropLabel").Text="Add to "+cur.Name;
        T("Heading").Text=cur.Name;T("Heading").ToolTip=cur.Name;
        T("Summary").Text=cur.Songs.Count==0?"0 tracks":cur.Songs.Count+" track"+(cur.Songs.Count==1?"":"s")+"  ·  "+Audio.Time(cur.Songs.Sum(a=>a.Frames))+" total";
    }
    void Tab(bool mix) {if(mix && solo!=null){EndSolo();UpdatePlayer();}SetGuide(false);queue=mix;search.Clear();Display();}
    void Display() {
        if(cur==null)return;
        string query=search.Text.Trim();
        Show("SearchHint",search.Text.Length==0);
        B("QueueTab").Content="Mix queue"+(plan.Count==0?"":"  "+plan.Count);
        foreach(var id in new[]{"LibraryTab","QueueTab"}) {
            bool selected=queue==(id=="QueueTab");
            B(id).BorderBrush=selected?Color("#E1E4E6"):Brushes.Transparent;B(id).Foreground=Color(selected?"#F1F2F3":"#999EA1");
        }
        T("Col2").Text=queue?"START":"FORMAT";T("Col4").Text=queue?"dB GAIN":"LUFS";
        int index=1;
        if(queue) {
            foreach(var row in plan)row.Index=index++;
            rows.ItemsSource=plan.Where(p=>p.Title.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToList();
        } else {
            var list=cur.Songs.Where(p=>p.Title.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).OrderBy(s=>s.Title,StringComparer.CurrentCultureIgnoreCase).ToList();
            foreach(var row in list)row.Index=index++;
            rows.ItemsSource=list;
        }
        bool empty=rows.Items.Count==0;
        Show("Headers",!empty);Show("Empty",empty);Show("ListBar",!empty);Show("Refresh",!queue);Show("Remove",!queue);Show("Browse",query==""&&!queue);Show("Art",query=="");
        T("EmptyTitle").Text=query!=""?"No matching tracks":queue?"No mix queued":"Drop tracks or folders here";
        T("EmptySub").Text=query!=""?"Try a different search.":queue?(cur.Songs.Count==0?"Add tracks to the library to get started.":"Set the duration, then click Shuffle mix."):"MP3, WAV, FLAC, M4A, OGG and more";
        B("Browse").Content=queue?"Shuffle mix":"Browse files";
        T("Tip").Text=queue?"Double-click a track to jump to it":"Double-click or press Enter to play here";
        B("Remove").IsEnabled=false;
    }
    void Remove() {
        if(queue||rows.SelectedItems.Count==0)return;
        var selection=rows.SelectedItems.Cast<Song>().ToList();
        if(!Confirm("Remove "+selection.Count+" track(s) from "+cur.Name+"? Files stay on disk."))return;
        cur.Songs.RemoveAll(selection.Contains);Reset();Side();Display();Persist();
    }
    async void Browse() {
        var d=new OpenFileDialog{Title="Add music to "+cur.Name,Multiselect=true,Filter="Audio files|"+string.Join(";",types.Select(t=>"*"+t))+"|All files|*.*"};
        if(d.ShowDialog(w)==true)await Import(d.FileNames,false);
    }
    void Begin(string message) {
        cancel=new CancellationTokenSource();active=true;
        Get<Grid>("Body").IsEnabled=false;
        Show("Busy",true);Show("Player",false);Report(message,0);
    }
    void Report(string message,double percent) { T("Status").Text=message;Get<ProgressBar>("Progress").Value=percent; }
    void End() {
        active=false;cancel.Dispose();cancel=null;
        Get<Grid>("Body").IsEnabled=true;Show("Busy",false);Show("Player",true);
    }
    static void Collect(string path,HashSet<string> files,ConcurrentQueue<string> failed,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        try {
            if(Directory.Exists(path)) {
                foreach(string f in Directory.EnumerateFiles(path))if(types.Contains(Path.GetExtension(f).ToLowerInvariant()))files.Add(Path.GetFullPath(f));
                foreach(string d in Directory.EnumerateDirectories(path))if((File.GetAttributes(d)&FileAttributes.ReparsePoint)==0)Collect(d,files,failed,token);
            } else if(types.Contains(Path.GetExtension(path).ToLowerInvariant())) files.Add(Path.GetFullPath(path));
            else failed.Enqueue(Path.GetFileName(path)+" — unsupported type");
        } catch(OperationCanceledException){throw;}catch(Exception e){failed.Enqueue(path+" — "+e.Message);}
    }
    async Task Import(string[] paths,bool refresh) {
        if(active)return;
        Begin("Looking for music…");
        var token=cancel.Token;
        var problems=new ConcurrentQueue<string>();
        var found=new ConcurrentBag<Song>();
        var known=lib.Folders.SelectMany(c=>c.Songs).GroupBy(a=>a.FileName,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.ToList(),StringComparer.OrdinalIgnoreCase);
        var existing=cur.Songs.ToDictionary(a=>a.FileName,StringComparer.OrdinalIgnoreCase);
        int done=0,all=0;
        try {
            await Task.Run(()=>{
                var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(string path in paths)Collect(path,files,problems,token);
                all=files.Count;
                Parallel.ForEach(files,new ParallelOptions{CancellationToken=token,MaxDegreeOfParallelism=4},file=>{
                    try {
                        token.ThrowIfCancellationRequested();
                        if(!existing.ContainsKey(file)||!existing[file].Current()) {
                            Song cached=known.ContainsKey(file)?known[file].FirstOrDefault(a=>a.Current()):null;
                            found.Add(cached??Audio.Analyze(file,token));
                        }
                    } catch(OperationCanceledException){throw;}
                    catch(Exception e){problems.Enqueue(Path.GetFileName(file)+" — "+e.Message);}
                    int n=Interlocked.Increment(ref done);
                    DispatcherReport("Measuring loudness   "+n+" / "+all+"     "+Path.GetFileName(file),100.0*n/all,token);
                });
            });
            token.ThrowIfCancellationRequested();
            if(found.Count>0) {
                foreach(var song in found)existing[song.FileName]=song;
                cur.Songs=existing.Values.ToList();Reset();Side();Tab(false);Persist();
            }
            if(problems.Count>0) {
                string log=Path.Combine(data,"Import issues.txt");
                File.WriteAllLines(log,problems,Encoding.UTF8);
                Info(found.Count+" added or updated. "+problems.Count+" could not be read.\n\n"+string.Join("\n",problems.Take(3)).SubstringSafe(440)+"\n\nDetails saved in "+log);
            } else if(found.Count==0)Info(all==0?"No supported audio files were found.":refresh?"All tracks are up to date.":"These tracks are already in this folder.");
        } catch(OperationCanceledException){}catch(Exception e){Info(e.GetBaseException().Message);}
        finally{End();}
    }
    void DispatcherReport(string msg,double pct,CancellationToken ct) {
        w.Dispatcher.BeginInvoke(new Action(()=>{if(active && cancel.Token==ct)Report(msg,pct);}));
    }
    long Target() {
        int m,s,e;
        if(!int.TryParse(cur.Minutes==""?"0":cur.Minutes,out m)||!int.TryParse(cur.Seconds==""?"0":cur.Seconds,out s)||!int.TryParse(cur.Extra==""?"0":cur.Extra,out e)||m<0||s<0||s>59||e<0||m+s==0||60L*m+s+e>14400)return 0;
        return (60L*m+s+e)*Audio.Hz;
    }
    void Changed() {
        if(loading)return;
        foreach(var id in fields)typeof(Channel).GetField(id).SetValue(cur,X(id).Text.Trim());
        foreach(var id in switches)typeof(Channel).GetField(id).SetValue(cur,C(id).IsChecked==true);
        X("Level").IsEnabled=cur.Match;Show("Auto",X("Count").Text=="");
        long total=Target();T("Total").Text=total==0?"—":Audio.Time(total);
        Reset();Display();
    }
    static double Parse(string text,double min,double max,string what) {
        double n;
        if(!double.TryParse(text.Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n)||n<min||n>max)
            throw new Exception(what+" must be between "+min+" and "+max+".");
        return n;
    }
    void Generate() {
        try {
            long target=Target();
            if(target==0)throw new Exception("Set a video duration above zero. Seconds must be 0–59 and the total mix can be up to 4 hours.");
            double fade=Parse(cur.Fade,0,20,"Crossfade in seconds");
            double? level=cur.Match?(double?)Parse(cur.Level,-40,-12,"Target LUFS"):null;
            int count=0;
            if(cur.Count!=""&&(!int.TryParse(cur.Count,out count)||count<1||count>5000))throw new Exception("Enter 1 to 5000 tracks, or leave Tracks blank for Auto.");
            if(cur.Songs.Count==0){Tab(false);Info("Drop music into "+cur.Name+" first.");return;}
            var usable=cur.Songs.Where(a=>a.Current()).ToList();
            if(usable.Count!=cur.Songs.Count) {
                if(usable.Count==0)throw new Exception("These files have moved or changed. Use Refresh or drop them in again.");
                if(!Confirm((cur.Songs.Count-usable.Count)+" track(s) have moved or changed. Shuffle without them?"))return;
            }
            var next=Planner.Pick(usable,target,(long)Math.Round(Audio.Hz*fade),count,level,plan.Count==0?null:plan[0].Song,cur.Repeat);
            Reset();plan=next;Tab(true);UpdatePlayer();Persist();
        } catch(Exception e){Info(e.Message);}
    }
    Song solo;
    string mixPath;
    double[] mixPeaks;
    long resume;
    long playbackLength {get{return solo==null?length:solo.Frames;}}
    void EndSolo() {
        if(solo==null)return;
        playing=opened=false;player.Close();DeleteFile(ready);
        solo=null;ready=mixPath;mixPath=null;peaks=mixPeaks;mixPeaks=null;position=resume;
    }
    async Task Listen(Song song) {
        if(active)return;
        if(solo==song){Seek(0);if(!playing)await Play();return;}
        if(!song.Current()){Info("This track has moved or changed. Refresh the library or add the file again.");return;}
        EndSolo();
        mixPath=ready;mixPeaks=peaks;resume=position;
        playing=opened=false;player.Close();
        ready=null;peaks=null;position=0;solo=song;
        UpdatePlayer();
        await Play();
        if(ready==null){EndSolo();UpdatePlayer();}
    }
    void Reset() {
        EndSolo();
        playing=opened=false;player.Close();position=0;
        DeleteFile(ready);ready=null;peaks=null;
        plan.Clear();UpdatePlayer();
    }
    void Seek(long pos) {
        position=Math.Min(playbackLength,Math.Max(0,pos));
        if(opened)player.Position=TimeSpan.FromSeconds((double)position/Audio.Hz);
        UpdatePlayer();
    }
    void UpdatePlayer() {
        bool has=plan.Count>0;
        B("Play").IsEnabled=has || solo!=null;
        B("Save").IsEnabled=has && solo==null;
        B("Save").ToolTip=solo==null?"Export the mix":"Open Mix queue to export your mix";
        Get<System.Windows.Shapes.Path>("PlayGlyph").Data=Geometry.Parse(playing?"M0,0 H5 V15 H0Z M9,0 H14 V15 H9Z":"M2,0 L15,8 L2,16Z");
        T("GenerateLabel").Text=has?"Reshuffle mix":"Shuffle mix";
        T("Now").Text=solo!=null?solo.Title:has?(playing?plan.Last(a=>a.Start<=Math.Max(position,0)).Title:cur.Name+" mix"):"Mix preview";
        T("Position").Text=(has||solo!=null)?Audio.Time(position)+"  /  "+Audio.Time(playbackLength):"0:00  /  0:00";
        wave.Cursor=(has||solo!=null)?Cursors.Hand:Cursors.Arrow;
        Paint();
    }
    // Procedural silver pressing. The specular highlights follow the circular grooves.
    static ImageSource Disc() {
        const int n=576;
        var pixels=new byte[n*n*4];
        var rng=new Random(251);
        for(int y=0;y<n;y++)for(int x=0;x<n;x++) {
            double u=(2.0*x+1-n)/(n-6),v=(2.0*y+1-n)/(n-6);
            double r=Math.Sqrt(u*u+v*v);
            if(r>1)continue;
            double a=Math.Atan2(v,u);
            double shine=Math.Pow(Math.Abs(Math.Cos(a+.69)),9);
            double narrow=Math.Pow(Math.Abs(Math.Cos(a+.82)),90);
            double fill=Math.Pow(Math.Abs(Math.Sin(a+.57)),18);
            double light=0.48+0.26*Math.Cos(2*a+1.2)+.16*Math.Cos(4*a-1.1)-v*.11;
            double metal=63+124*light+64*shine+32*narrow+72*fill;
            double grain=(rng.NextDouble()-.5)*12;
            double k=metal+grain+Math.Cos(455*r)*9+4*Math.Sin(887*r);
            if(r>.986)k=r>.994?115-84*v:201-52*v;
            else if(r>.969)k=metal*.55;
            else if(r>.962)k=metal*1.25;
            else if(r>.388) {
                double groove=0.76+.14*Math.Cos(391*r)+.08*Math.Sin(445*r);
                k=(metal-20)*groove+grain+20*shine;
                if(Math.Abs(r-.55)<.006||Math.Abs(r-.698)<.005||Math.Abs(r-.845)<.004)k*=.64;
            }
            else if(r>.341)k=metal*.56;
            else if(r>.327)k=metal*1.12;
            else if(r>.31)k=24+39*light;
            else if(r>.302)k=135-44*v;
            else {
                k=21-12*v+grain*.42;
                double p=u+v*.32+.158;
                if(Math.Abs(v)<.102 && p>0 && p<.316 && p%.115<.086) k=214-230*v;
            }
            int i=(y*n+x)*4;
            pixels[i]=(byte)Math.Max(0,Math.Min(255,k+5));
            pixels[i+1]=(byte)Math.Max(0,Math.Min(255,k+2));
            pixels[i+2]=(byte)Math.Max(0,Math.Min(255,k));
            pixels[i+3]=255;
        }
        var bmp=System.Windows.Media.Imaging.BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,pixels,n*4);
        bmp.Freeze();return bmp;
    }
    void Paint() {
        long duration=playbackLength;
        if(wave==null)return;
        wave.Children.Clear();
        double width=wave.ActualWidth,h=wave.ActualHeight;
        if(width<3)return;

        var geom=new StreamGeometry();var played=new StreamGeometry();
        using(var lines=geom.Open())using(var on=played.Open()) {
            for(double x=2;x<width;x+=3) {
                double bar=peaks==null?(duration==0?1:5):Math.Max(2,h*.90*peaks[(int)(x/width*peaks.Length)]);
                var g=(duration>0&&x/width<=(double)position/duration)?on:lines;
                g.BeginFigure(new Point(x,(h-bar)/2),false,false);g.LineTo(new Point(x,(h+bar)/2),true,false);
            }
        }
        wave.Children.Add(new System.Windows.Shapes.Path{Data=geom,Stroke=Color(duration==0?"#505457":"#81868A"),StrokeThickness=1.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
        wave.Children.Add(new System.Windows.Shapes.Path{Data=played,Stroke=Color("#F0F3F5"),StrokeThickness=1.6});
        if(duration>0) {
            double cursor=width*position/duration;
            wave.Children.Add(new System.Windows.Shapes.Line{X1=cursor,X2=cursor,Y1=0,Y2=h,Stroke=Brushes.White,StrokeThickness=1.5});
        }
        if(solo==null && duration>0)foreach(var part in plan.Skip(1)) {
            double x=width*part.Start/duration;
            wave.Children.Add(new System.Windows.Shapes.Line{X1=x,X2=x,Y1=7,Y2=h-7,Stroke=Color("#CFD3D6"),StrokeThickness=1});
        }
    }
    async Task Build() {
        if(ready!=null && File.Exists(ready))return;
        var path=Path.Combine(temp,"mix-"+Guid.NewGuid()+".wav");
        var ct=cancel.Token;
        var total=playbackLength;
        var parts=solo==null?plan:new List<Part>{new Part{Song=solo,Length=solo.Frames}};
        try {
            peaks=await Task.Run(()=>{
                int prev=-1;
                Audio.Render(parts,path,ct,(pos,i)=>{
                    int pct=(int)(pos*100/total);
                    if(pct!=prev){prev=pct;DispatcherReport(solo!=null?"Loading track     "+solo.Title:"Preparing mix   "+(i+1)+" / "+plan.Count+"     "+plan[i].Title,pct,ct);}
                });
                ct.ThrowIfCancellationRequested();
                return Audio.Wave(path,total);
            });
            ct.ThrowIfCancellationRequested();
            ready=path;UpdatePlayer();
        }catch{DeleteFile(path);throw;}
    }
    async Task Play() {
        if(active || (solo==null && plan.Count==0))return;
        if(playing){player.Pause();playing=false;UpdatePlayer();return;}
        Begin("Preparing preview…");
        try {
            await Build();
            playing=true;
            if(!opened)player.Open(new Uri(ready));
            else player.Play();
            UpdatePlayer();
        } catch(Exception ex){if(!cancel.IsCancellationRequested)Info(ex.Message);}
        finally{End();}
    }
    string Tracklist() {
        var sb=new StringBuilder();
        sb.AppendLine(cur.Name+"  |  "+Audio.Time(length)+"  |  48 kHz stereo, 24-bit WAV");
        sb.AppendLine("Start\tLength\tGain (dB)\tTrack");
        foreach(var a in plan)sb.AppendLine(Audio.Precise(a.Start)+"\t"+Audio.Precise(a.Length)+"\t"+a.Loudness+"\t"+a.Title);
        return sb.ToString();
    }
    async Task WriteMix(string output,string cue) {
        if(solo!=null)throw new InvalidOperationException("Return to Mix queue before exporting.");
        await Build();
        var token=cancel.Token;
        var partial=output+"."+Guid.NewGuid()+".tmp";
        try {
            Report("Saving WAV…",99);
            using(var source=File.Open(ready,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
            using(var dest=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true))
                await source.CopyToAsync(dest,131072,token);
            token.ThrowIfCancellationRequested();
            if(File.Exists(output))File.Replace(partial,output,null);else File.Move(partial,output);
            if(cue!=null) {
                try {using(var fs=new FileStream(cue,FileMode.CreateNew))using(var wr=new StreamWriter(fs,Encoding.UTF8))wr.Write(Tracklist());}
                catch(Exception e){Info("WAV saved. Could not write tracklist.\n"+e.Message);}
            }
            lib.Output=Path.GetDirectoryName(output);Persist();
        } finally {DeleteFile(partial);}
    }
    async Task Export() {
        if(active||solo!=null||plan.Count==0)return;
        var name=string.Concat(cur.Name.Split(Path.GetInvalidFileNameChars()));
        var dlg=new SaveFileDialog{Title="Export mix",FileName=name+" - "+TimeSpan.FromSeconds((double)length/Audio.Hz).ToString(@"hh\hmm\mss\s")+" - "+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".wav",Filter="WAV audio (*.wav)|*.wav",DefaultExt=".wav",OverwritePrompt=true};
        if(Directory.Exists(lib.Output))dlg.InitialDirectory=lib.Output;
        if(dlg.ShowDialog(w)!=true)return;
        string path=dlg.FileName;
        if(!path.EndsWith(".wav",StringComparison.OrdinalIgnoreCase)||lib.Folders.SelectMany(c=>c.Songs).Any(s=>string.Equals(s.FileName,path,StringComparison.OrdinalIgnoreCase))||path.StartsWith(temp+"\\",StringComparison.OrdinalIgnoreCase)){Info("Choose a new WAV filename outside the preview folder. Source files are protected.");return;}
        string cue=lib.Cue?Path.ChangeExtension(path,".txt"):null;
        if(cue!=null && File.Exists(cue))cue=Path.ChangeExtension(path,"tracklist-"+DateTime.Now.Ticks+".txt");
        Begin("Preparing WAV…");
        try {await WriteMix(path,cue);Info("Saved "+Audio.Time(length)+" of audio"+(cue==null?"":" and a tracklist")+".\n\n"+path);}
        catch(Exception e){if(!cancel.IsCancellationRequested)Info(e.Message);}
        finally{End();}
    }
}
static class Strings {public static string SubstringSafe(this string s,int n){return s.Length>n?s.Substring(0,n)+"…":s;}}
}
