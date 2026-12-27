using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
namespace Mixdeck {
partial class App {
    void Shot(string name) {
        w.UpdateLayout();
        var c=(FrameworkElement)w.Content;
        var bmp=new RenderTargetBitmap((int)c.ActualWidth,(int)c.ActualHeight,96,96,PixelFormats.Pbgra32);
        bmp.Render(c);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(Path.Combine(data,name+".png")))png.Save(f);
    }
    void Log(string text){File.AppendAllText(Path.Combine(data,"report.txt"),text+"\r\n");}
    void Click(string id){B(id).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));}
    bool started;
    async Task Test() {
        if(started)return;
        started=true;
        try{
            player.Volume=0;
            if(!File.Exists(db) && !File.Exists(db+".bak")) {
                if(lib.Folders.Count!=1 || cur.Name!="Library" || cur.Songs.Count!=0)
                    throw new Exception("A fresh profile must have one empty Library folder.");
                Log("Fresh profile has one empty Library folder");
            }
            Select(0);X("Minutes").Text="15";X("Extra").Text="60";X("Count").Text="";X("Seconds").Text="00";cur.Songs.Clear();Side();Display();Shot("empty");
            Log("Starting scan");
            await Import(new[]{Path.Combine(Home,"Tests","Inputs"),Path.Combine(Home,"Tests","Inputs","Song 10.mp3")},false);
            Log("Tracks "+cur.Songs.Count);
            if(cur.Songs.Count!=100)throw new Exception("Expected 100 files");
            await Task.Delay(150);Shot("loaded");
            if(lib.Folders.Count==1)lib.Folders.Add(new Channel{Name="Second library"});
            Select(1);if(cur.Songs.Count!=0)throw new Exception("Folder not isolated");
            Select(0);X("Minutes").Text="15";X("Extra").Text="60";X("Count").Text="";X("Seconds").Text="00";C("Repeat").IsChecked=false;
            Generate();
            var orig=plan.First().Song;
            Generate();
            if(orig==plan.First().Song||plan.Select(a=>a.Song).Distinct().Count()!=plan.Count)throw new Exception("Shuffle failed");
            Log("Randomized plan "+plan.Count+" tracks, duration "+length);
            X("Minutes").Text="0";X("Seconds").Text="30";X("Extra").Text="2";X("Count").Text="4";Generate();
            if(plan.Count!=4||length!=32*48000)throw new Exception("Wrong plan");
            Begin("Rendering");
            string output=Path.Combine(data,"audio.wav"),cue=Path.Combine(data,"audio.txt");
            DeleteFile(cue);
            try{await WriteMix(output,cue);}finally{End();}
            Log("Exported WAV and cue "+File.Exists(cue));
            await Play();await Task.Delay(1500);Log("Preview opened "+opened+" position "+position);Seek(10*48000);await Task.Delay(700);Log("Seek position "+position);
            Shot("queue");
            rows.SelectedIndex=1;
            var selected=rows.SelectedItem;
            long before=position;
            Click("Help");
            await Task.Delay(200);
            if(!GuideOpen || Get<Grid>("TrackPane").IsVisible || !playing || position<before)throw new Exception("Guide interrupted playback");
            Shot("guide");
            Click("CloseGuide");
            if(GuideOpen || !queue || rows.SelectedItem!=selected || plan.Count!=4)throw new Exception("Guide changed queue");
            if(playing)await Play();
            w.Width=960;w.Height=610;await Task.Delay(350);Shot("small");
            long paused=position;
            Click("Help");
            for(int i=0;i<4;i++) {
                Click("GuideTab"+i);
                await Task.Delay(120);
                if(!Get<StackPanel>("GuidePage"+i).IsVisible)throw new Exception("Missing guide page");
                var scroll=Get<ScrollViewer>("GuideScroll");
                if(scroll.VerticalOffset>0 || scroll.ScrollableWidth>0)throw new Exception("Guide layout");
                Shot("guide-small"+i);
                scroll.ScrollToEnd();
                await Task.Delay(100);
                if(scroll.VerticalOffset!=scroll.ScrollableHeight)throw new Exception("Could not scroll guide");
            }
            Click("Help");
            if(GuideOpen || position!=paused || rows.SelectedItem!=selected || playing)throw new Exception("Guide changed paused mix");
            Log("Guide tabs, scroll, back, playback and queue passed");
            var saved=Load(db);
            if(saved.Folders[0].Songs.Count!=100||saved.Folders[0].Count!="4")throw new Exception("Persistence failure");
            var oldPath=ready;
            Tab(false);
            var song=cur.Songs.First(a=>a.Type=="MP3");
            await Listen(song);
            await Task.Delay(1400);
            if(!opened || !playing || solo!=song || peaks==null || B("Save").IsEnabled)throw new Exception("Song did not open");
            Seek(4*48000);await Task.Delay(350);await Play();
            Shot("solo");
            Tab(true);
            if(ready!=oldPath || plan.Count!=4 || position!=paused || !B("Save").IsEnabled)throw new Exception("Lost mix");
            var other=new Channel{Name="Temporary",Songs=new System.Collections.Generic.List<Song>{song}};
            lib.Folders.Add(other);Side();w.UpdateLayout();
            var row=(ListBoxItem)folders.ItemContainerGenerator.ContainerFromIndex(2);
            var menu=FolderMenu(other,row);
            await Task.Delay(160);
            if(!menu.IsOpen||menu.Items.Count!=2)throw new Exception("Menu failed");
            menu.IsOpen=false;
            w.Dispatcher.BeginInvoke(new Action(()=>{
                var dialog=System.Windows.Application.Current.Windows.Cast<Window>().First(a=>a!=w);
                var body=(StackPanel)dialog.Content;
                ((TextBox)body.Children[0]).Text="Renamed";
                ((Button)body.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }));
            Folder(true,other);
            if(Load(db).Folders.Last().Name!="Renamed")throw new Exception("Rename failed");
            RemoveChannel(other);
            if(!File.Exists(song.FileName)||Load(db).Folders.Count!=2||plan.Count!=4)throw new Exception("Delete failed");
            Log("Song playback, queue restore, folder menu, rename and removal passed");
            Log("PASS");
        } catch(Exception e){Log(e.ToString());}
        w.Close();
    }
}
}
