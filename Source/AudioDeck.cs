using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Web.Script.Serialization;

namespace AudioDeck {
public class Request {
    public int id, folder, tint;
    public string op, name, cover, output, song;
    public bool cue, skipMissing;
    public string[] paths;
    public Channel settings;
}

// One serialized command stream owns the original XML library and audio plan.
// Only cancellation can interrupt a command. No file timestamps cross JS as doubles.
class Engine {
    readonly string home, db, temp;
    readonly XmlSerializer xml = new XmlSerializer(typeof(Library));
    readonly StringComparer paths = StringComparer.OrdinalIgnoreCase;
    Library lib;
    Channel cur {get{return lib.Folders[lib.Selected];}}
    List<Part> plan = new List<Part>();
    string ready, solo;
    string mixName;
    double[] peaks;
    long length {get{return plan.Count==0?0:plan.Last().Start+plan.Last().Length;}}
    static string[] types=".mp3 .wav .flac .m4a .ogg .opus .aac .aiff .aif .wma .mp2 .alac .mka .weba .caf .ac3 .oga .wv .ape .webm .mp4".Split(' ');
    static JavaScriptSerializer Json() {
        return new JavaScriptSerializer { MaxJsonLength=int.MaxValue };
    }
    static void Reply(object message) {
        Console.WriteLine(Json().Serialize(message));
    }
    static void Main(string[] args) {
        Console.InputEncoding=new UTF8Encoding(false);
        Console.OutputEncoding=new UTF8Encoding(false);
        var engine=new Engine(args[0]);
        var jobs=new BlockingCollection<Request>();
        var pending=new ConcurrentDictionary<int,CancellationTokenSource>();
        var consumer=Task.Run(()=>{
            foreach(var job in jobs.GetConsumingEnumerable()) {
                var cancel=pending[job.id];
                try {
                    cancel.Token.ThrowIfCancellationRequested();
                    var result=engine.Execute(job,cancel.Token);
                    Reply(new {job.id,result});
                } catch(Exception ex) {
                    Reply(new {job.id,error=cancel.IsCancellationRequested?"Cancelled":ex.GetBaseException().Message});
                } finally {
                    pending.TryRemove(job.id,out cancel);
                    cancel.Dispose();
                }
            }
        });
        string line;
        while((line=Console.ReadLine())!=null) {
            var job=Json().Deserialize<Request>(line);
            if(job.op=="cancel"){
                CancellationTokenSource source;
                if(pending.TryGetValue(job.id,out source))try{source.Cancel();}catch(ObjectDisposedException){}
                continue;
            }
            pending[job.id]=new CancellationTokenSource();
            jobs.Add(job);
        }
        jobs.CompleteAdding();
        consumer.Wait();
        engine.ClearPreview();
    }
    Engine(string folder) {
        home=folder;
        db=Path.Combine(home,"library.xml");
        temp=Path.Combine(home,"DeckPreview");
        Directory.CreateDirectory(temp);
        foreach(var file in Directory.GetFiles(temp,"*.wav"))DeleteFile(file);
        try {lib=Load();}
        catch {
            if(!File.Exists(db+".bak"))throw;
            lib=Read(db+".bak");
            if(File.Exists(db))File.Move(db,db+".broken-"+DateTime.UtcNow.Ticks);
        }
        if(lib.Folders.Count==0)lib.Folders.Add(new Channel{Name="Library"});
        lib.Selected=Math.Max(0,Math.Min(lib.Selected,lib.Folders.Count-1));
    }
    Library Read(string path) {
        using(var input=File.OpenRead(path))return (Library)xml.Deserialize(input);
    }
    Library Load() {
        if(File.Exists(db))return Read(db);
        return File.Exists(db+".bak")?Read(db+".bak"):new Library();
    }
    void Persist() {
        try {
            using(var stream=File.Create(db+".new"))xml.Serialize(stream,lib);
            if(File.Exists(db))File.Replace(db+".new",db,db+".bak");
            else File.Move(db+".new",db);
        } catch { lib=Load();throw; }
    }
    static void DeleteFile(string file){
        if(file!=null)try{File.Delete(file);}catch(IOException){}
    }
    void ClearPreview(){
        DeleteFile(ready);DeleteFile(solo);
        ready=solo=null;peaks=null;
    }
    object State() {
        return new {
            lib.Selected,lib.Output,lib.Cue,
            folders=lib.Folders.Select((f,i)=>new {
                id=i,f.Name,f.Cover,f.Tint,
                settings=new {f.Minutes,f.Seconds,f.Extra,f.Fade,f.Count,f.Repeat,f.Match,f.Level},
                songs=f.Songs.Select(s=>new {
                    path=s.FileName,title=s.Title,format=s.Type,seconds=s.Frames/(double)Audio.Hz,
                    lu=s.LU,added=s.Added>0?s.Added:s.Stamp/10000-62135596800000L
                })
            })
        };
    }
    void SetSettings(Channel folder,Channel values) {
        folder.Minutes=values.Minutes;folder.Seconds=values.Seconds;folder.Extra=values.Extra;
        folder.Count=values.Count;folder.Repeat=values.Repeat;folder.Fade=values.Fade;
        folder.Match=values.Match;folder.Level=values.Level;
    }
    object Execute(Request req,CancellationToken token) {
        Channel folder=req.folder<0?null:lib.Folders[req.folder];
        switch(req.op) {
            case "info":return State();
            case "select":lib.Selected=req.folder;break;
            case "cue":lib.Cue=req.cue;break;
            case "settings":SetSettings(folder,req.settings);break;
            case "folder":
                string name=req.name.Trim();
                if(name.Length==0 || name.Length>60 || lib.Folders.Any(f=>f!=folder && paths.Equals(f.Name,name)))
                    throw new Exception("Enter a unique folder name of up to 60 characters.");
                if(folder==null) {
                    folder=new Channel();
                    lib.Folders.Add(folder);
                    lib.Selected=lib.Folders.Count-1;
                }
                if(mixName==folder.Name)mixName=name;
                folder.Name=name;folder.Tint=req.tint;
                if(req.cover!=null)folder.Cover=req.cover;
                break;
            case "delete":
                var current=cur;
                lib.Folders.Remove(folder);
                if(lib.Folders.Count==0)lib.Folders.Add(new Channel{Name="Library"});
                lib.Selected=Math.Max(0,lib.Folders.IndexOf(current));
                break;
            case "remove":
                var remove=new HashSet<string>(req.paths,paths);
                folder.Songs.RemoveAll(s=>remove.Contains(s.FileName));
                break;
            case "import":case "refresh":
                return Import(req,folder,token);
            case "shuffle":
                lib.Selected=req.folder;
                SetSettings(folder,req.settings);
                Persist();
                return Generate(req.skipMissing);
            case "listen":
                var song=lib.Folders.SelectMany(f=>f.Songs).First(s=>paths.Equals(s.FileName,req.song));
                return Prepare(song,token);
            case "preview":return Prepare(null,token);
            case "export":return Export(req.output,token);
            default:throw new Exception("Unknown command");
        }
        Persist();
        return req.op=="settings"||req.op=="select"||req.op=="cue"?null:State();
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

    object Import(Request req,Channel folder,CancellationToken token) {
        var problems=new ConcurrentQueue<string>();
        var files=new HashSet<string>(paths);
        var existing=folder.Songs.ToDictionary(s=>s.FileName,paths);
        foreach(string path in req.op=="refresh"?existing.Keys.ToArray():req.paths)
            Collect(path,files,problems,token);
        var ordered=files.ToList();
        var known=lib.Folders.SelectMany(f=>f.Songs).ToLookup(s=>s.FileName,paths);
        var found=new ConcurrentDictionary<string,Song>(paths);
        int done=0;
        Parallel.ForEach(ordered,new ParallelOptions{CancellationToken=token,MaxDegreeOfParallelism=4},file=>{
            try {
                if(!existing.ContainsKey(file)||!existing[file].Current()) {
                    var song=known[file].FirstOrDefault(s=>s.Current())??Audio.Analyze(file,token);
                    found[file]=new Song{FileName=file,Frames=song.Frames,Stamp=song.Stamp,Bytes=song.Bytes,LU=song.LU};
                }
            } catch(OperationCanceledException){throw;}
            catch(Exception e){problems.Enqueue(Path.GetFileName(file)+" - "+e.Message);}
            int n=Interlocked.Increment(ref done);
            if(n%Math.Max(1,files.Count/100)==0)Reply(new {req.id,progress=100*n/files.Count,message="Scanning "+n+" / "+files.Count});
        });
        token.ThrowIfCancellationRequested();
        long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        int index=0;
        foreach(var file in ordered) {
            Song song;
            if(!found.TryGetValue(file,out song))continue;
            song.Added=existing.ContainsKey(file)?existing[file].Added:now+index++;
            existing[file]=song;
        }
        folder.Songs=existing.Values.ToList();
        if(found.Count>0)Persist();
        if(problems.Count>0)File.WriteAllLines(Path.Combine(home,"Import issues.txt"),problems);
        return new {state=State(),count=found.Count,errors=problems.Count,first=problems.FirstOrDefault()};
    }
    long Target() {
        int m,s,e;
        if(!int.TryParse(cur.Minutes==""?"0":cur.Minutes,out m)||!int.TryParse(cur.Seconds==""?"0":cur.Seconds,out s)||!int.TryParse(cur.Extra==""?"0":cur.Extra,out e)||m<0||s<0||s>59||e<0||m+s==0||60L*m+s+e>14400)return 0;
        return (60L*m+s+e)*Audio.Hz;
    }

    static double Parse(string text,double min,double max,string what) {
        double n;
        if(!double.TryParse(text.Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n)||n<min||n>max)
            throw new Exception(what+" must be between "+min+" and "+max+".");
        return n;
    }

    object Generate(bool skipMissing) {
        long target=Target();
        if(target==0)throw new Exception("Set a video duration above zero. Seconds must be 0–59 and the total mix can be up to 4 hours.");
        double fade=Parse(cur.Fade,0,20,"Crossfade in seconds");
        double? level=cur.Match?(double?)Parse(cur.Level,-40,-12,"Target LUFS"):null;
        int count=0;
        if(cur.Count!=""&&(!int.TryParse(cur.Count,out count)||count<1||count>5000))throw new Exception("Enter 1 to 5000 tracks, or leave Tracks blank for Auto.");

        var usable=cur.Songs.Where(s=>s.Current()).ToList();
        if(usable.Count==0)throw new Exception("Add music to the folder or refresh the changed files.");
        if(!skipMissing && usable.Count!=cur.Songs.Count)return new {missing=cur.Songs.Count-usable.Count};
        var next=Planner.Pick(usable,target,(long)Math.Round(Audio.Hz*fade),count,level,plan.Count==0?null:plan[0].Song,cur.Repeat);
        DeleteFile(ready);ready=null;peaks=null;
        plan=next;mixName=cur.Name;
        return new {name=mixName,seconds=length/(double)Audio.Hz,parts=plan.Select(p=>new {
            path=p.FileName,title=p.Title,start=p.Start/(double)Audio.Hz,seconds=p.Length/(double)Audio.Hz,gain=p.Gain
        })};
    }
    object Prepare(Song song,CancellationToken token) {
        if(song==null && ready!=null && File.Exists(ready))return new {file=ready,peaks};
        var parts=song==null?plan:new List<Part>{new Part{Song=song,Length=song.Frames}};
        long total=song==null?length:song.Frames;
        if(total==0)throw new Exception("Shuffle a mix first.");
        string path=Path.Combine(temp,Guid.NewGuid()+".wav");
        try {
            int last=-1;
            Audio.Render(parts,path,token,(pos,i)=>{
                int progress=(int)(pos*100/total);
                if(last==progress)return;
                last=progress;
                Reply(new {progress,message=(song==null?"Preparing mix · ":"Loading · ")+parts[i].Title});
            });
            token.ThrowIfCancellationRequested();
            var samples=Audio.Wave(path,total);
            if(song==null){ready=path;peaks=samples;}
            else {DeleteFile(solo);solo=path;}
            return new {file=path,peaks=samples};
        } catch{DeleteFile(path);throw;}
    }
    string Tracklist() {
        var sb=new StringBuilder();
        sb.AppendLine(mixName+"  |  "+Audio.Time(length)+"  |  48 kHz stereo, 24-bit WAV");
        sb.AppendLine("Start\tLength\tGain (dB)\tTrack");
        foreach(var a in plan)sb.AppendLine(Audio.Precise(a.Start)+"\t"+Audio.Precise(a.Length)+"\t"+a.Loudness+"\t"+a.Title);
        return sb.ToString();
    }

    object Export(string output,CancellationToken token) {
        if(!output.EndsWith(".wav",StringComparison.OrdinalIgnoreCase) ||
           output.StartsWith(temp+"\\",StringComparison.OrdinalIgnoreCase) ||
           plan.Any(p=>paths.Equals(p.FileName,output)) ||
           lib.Folders.SelectMany(f=>f.Songs).Any(s=>paths.Equals(s.FileName,output)))
            throw new Exception("Choose a new WAV file outside the preview folder.");
        Prepare(null,token);
        string partial=output+"."+Guid.NewGuid()+".tmp";
        try {
            Reply(new {progress=99,message="Saving WAV"});
            using(var src=File.OpenRead(ready))
            using(var dest=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                src.CopyToAsync(dest,131072,token).GetAwaiter().GetResult();
            token.ThrowIfCancellationRequested();
            if(File.Exists(output))File.Replace(partial,output,null);
            else File.Move(partial,output);
        } finally {DeleteFile(partial);}
        string warning=null;
        if(lib.Cue) {
            string cue=Path.ChangeExtension(output,".txt");
            if(File.Exists(cue))cue=Path.ChangeExtension(output,"tracklist-"+DateTime.Now.Ticks+".txt");
            try {
                using(var file=new FileStream(cue,FileMode.CreateNew))
                using(var writer=new StreamWriter(file,Encoding.UTF8))writer.Write(Tracklist());
            } catch(Exception e){warning="WAV saved. Tracklist failed. "+e.Message;}
        }
        lib.Output=Path.GetDirectoryName(output);
        Persist();
        return new {lib.Output,warning};
    }
}
}

