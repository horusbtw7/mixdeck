using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Xml.Serialization;

namespace Mixdeck {
public class Song {
    [XmlIgnore] public int Index { get; set; }
    public string FileName;
    public long Frames, Stamp, Bytes;
    public double LU;
    [XmlIgnore] public string Title { get { return Path.GetFileNameWithoutExtension(FileName); } }
    [XmlIgnore] public string Type { get { return Path.GetExtension(FileName).TrimStart('.').ToUpperInvariant(); } }
    [XmlIgnore] public string Duration { get { return Audio.Time(Frames); } }
    [XmlIgnore] public string Loudness { get { return LU.ToString("0.0"); } }
    public bool Current() {
        try { var f=new FileInfo(FileName); return f.Exists && f.Length==Bytes && f.LastWriteTimeUtc.Ticks==Stamp; }
        catch { return false; }
    }
}
public class Channel {
    public string Name;
    public List<Song> Songs = new List<Song>();
    public string Minutes="15", Seconds="0", Extra="60", Count="", Fade="2", Level="-20";
    public bool Repeat=false, Match=true;
}
public class Library {
    public List<Channel> Folders = new List<Channel>();
    public int Selected;
    public string Output;
    public bool Cue=true;
}
public class Part {
    public int Index { get; set; }
    public Song Song;
    public long Start, Length, Overlap;
    public double Gain;
    public string Title { get { return Song.Title; } }
    public string FileName { get { return Song.FileName; } }
    public string Type { get { return Audio.Time(Start); } }
    public string Duration { get { return Audio.Time(Length); } }
    public string Loudness { get { return Gain.ToString("+0.0;-0.0;0.0"); } }
}
public static class Planner {
    static readonly Random rng = new Random();
    static void Shuffle(List<Song> bag,Song previous) {
        for(int i=bag.Count-1;i>0;i--) {
            int j=rng.Next(i+1); var t=bag[j]; bag[j]=bag[i]; bag[i]=t;
        }
        if(bag.Count>1 && bag[0]==previous) {
            int i=rng.Next(1,bag.Count); bag[0]=bag[i]; bag[i]=previous;
        }
    }
    public static List<Part> Pick(List<Song> songs,long target,long fade,int count,double? level,Song previous,bool repeat) {
        if(songs.Count==0) throw new Exception("Add music to this folder first.");
        var bag=songs.ToList();
        if(count>0 && count>bag.Count && !repeat) throw new Exception("Choose fewer tracks or turn on repeats.");
        if(count>0 && target<count*Audio.Hz) throw new Exception("Allow at least a second per track.");
        var list=new List<Part>();
        long pos=0;
        if(count>0) {
            // A fixed count shares the duration evenly. Shorter tracks contribute their full length.
            fade=Math.Min(fade,Math.Min(target/count/3,bag.Min(s=>s.Frames)/3));
            long required=target+fade*(count-1);
            Shuffle(bag,previous);
            var chosen=new List<Song>();
            while(chosen.Count<count) {
                int take=Math.Min(count-chosen.Count,bag.Count);
                if(take==bag.Count) chosen.AddRange(bag);
                else {
                    long need=required-chosen.Sum(s=>s.Frames);
                    var remaining=bag.ToList();
                    while(take>0) {
                        var best=remaining.OrderByDescending(s=>s.Frames).Take(take).ToList();
                        long capacity=best.Sum(s=>s.Frames);
                        if(capacity<need) throw new Exception("These tracks cannot cover the mix with that count. Clear Tracks for Auto, increase the count, or shorten the crossfade.");
                        long min=need-(capacity-best.Last().Frames);
                        var next=remaining.First(s=>s.Frames>=min);
                        chosen.Add(next); remaining.Remove(next); need-=next.Frames; take--;
                    }
                }
                if(chosen.Count<count) Shuffle(bag,chosen.Last());
            }
            if(chosen.Sum(s=>s.Frames)<required) throw new Exception("Increase the track count or clear Tracks for Auto.");
            var lens=new long[count]; int left=count;
            foreach(int i in Enumerable.Range(0,count).OrderBy(k=>chosen[k].Frames)) {
                lens[i]=Math.Min(chosen[i].Frames,required/left);
                required-=lens[i]; left--;
            }
            for(int i=0;i<count;i++) {
                long overlap=i==0?0:fade;
                list.Add(new Part{Song=chosen[i],Start=pos-overlap,Length=lens[i],Overlap=overlap});
                pos+=lens[i]-overlap;
            }
        } else {
            while(pos<target) {
                Shuffle(bag,list.Count>0?list.Last().Song:previous);
                foreach(var s in bag) {
                    long overlap=pos==0?0:Math.Min(fade,Math.Min(list.Last().Length,s.Frames)/3);
                    long length=Math.Min(target-pos+overlap,s.Frames);
                    list.Add(new Part{Song=s,Start=pos-overlap,Length=length,Overlap=overlap});
                    pos+=length-overlap;
                    if(pos>=target) break;
                    if(list.Count>=5000) throw new Exception("Choose longer songs or a shorter mix.");
                }
                if(pos<target && !repeat) throw new Exception("This folder covers "+Audio.Time(pos)+" with this crossfade. Add more music, reduce the duration, or turn on repeats.");
            }
        }
        foreach(var p in list) p.Gain=level.HasValue?level.Value-p.Song.LU:0;
        return list;
    }

}
public static class Audio {
    public const int Hz=48000;
    public static string Tool=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Tools","ffmpeg.exe");
    public static string Time(long frames) {
        var t=TimeSpan.FromSeconds(Math.Round((double)frames/Hz));
        return t.ToString(t.TotalHours>=1?@"h\:mm\:ss":@"m\:ss");
    }
    public static string Precise(long frames) {return TimeSpan.FromSeconds((double)frames/Hz).ToString(@"hh\:mm\:ss\.fff");}
    public static string F(double n) {return n.ToString("0.########",CultureInfo.InvariantCulture);}
    static string Q(string path) { return "\""+path+"\""; }
    static Process Open(string args,bool input) {
        var si=new ProcessStartInfo(Tool,"-hide_banner -nostdin -nostats "+args) {
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=!input,RedirectStandardInput=input,
            StandardErrorEncoding=Encoding.UTF8
        };
        return Process.Start(si);
    }
    static void Kill(Process p) { try { if(!p.HasExited)p.Kill(); }catch{} }
    static void Check(Process p,string err,CancellationToken ct) {
        p.WaitForExit(); ct.ThrowIfCancellationRequested();
        if(p.ExitCode!=0) throw new IOException(string.Join("\n",err.Split('\n').Where(t=>t.Trim()!="").Reverse().Take(5).Reverse()));
    }
    const string Format="aformat=sample_fmts=flt:sample_rates=48000:channel_layouts=stereo,asetpts=N/SR/TB";
    static string Input(string file) {return "-xerror -threads 1 -filter_threads 1 -i "+Q(file)+" -map 0:a:0 -vn -sn -dn ";}
    public static Song Analyze(string file,CancellationToken ct) {
        var f=new FileInfo(file);
        var s=new Song{FileName=f.FullName,Stamp=f.LastWriteTimeUtc.Ticks,Bytes=f.Length};
        using(var p=Open("-loglevel info -progress pipe:1 "+Input(file)+"-af "+Format+",ebur128=framelog=verbose -f null -",false))
        using(ct.Register(()=>Kill(p))) {
            var log=p.StandardError.ReadToEndAsync();
            var progress=p.StandardOutput.ReadToEnd();
            string err=log.Result; Check(p,err,ct);
            var lu=Regex.Matches(err,@"\bI:\s*(-?\d+(?:\.\d+)?) LUFS");
            var us=Regex.Matches(progress,@"out_time_us=(\d+)");
            if(lu.Count==0 || us.Count==0) throw new Exception("Could not measure this track.");
            s.LU=double.Parse(lu[lu.Count-1].Groups[1].Value,CultureInfo.InvariantCulture);
            s.Frames=(long)Math.Round(long.Parse(us[us.Count-1].Groups[1].Value)*0.048);
            if(s.Frames<Hz || s.LU<=-69.9) throw new Exception("Silent or shorter than one second.");
            if(!s.Current()) throw new Exception("File changed while reading.");
            return s;
        }
    }
    static void Read(Stream src,byte[] b,int n,CancellationToken ct) {
        int off=0;
        while(off<n) {
            ct.ThrowIfCancellationRequested();
            int got=src.Read(b,off,n-off);
            if(got==0) throw new IOException("The source ended early. Check the file and scan the folder again.");
            off+=got;
        }
    }
    // Only the overlap is buffered. The rest streams straight to the final peak limiter.
    static void WritePart(Part a,int tail,ref byte[] pending,Stream output, CancellationToken ct,Action<long> progress) {
        if(!a.Song.Current()) throw new IOException(a.Title+" has moved or changed. Refresh this folder.");
        using(var p=Open("-v error "+Input(a.FileName)+"-af "+Format+",atrim=end_sample="+a.Length+",volume="+F(a.Gain)+"dB -f f32le pipe:1",false))
        using(ct.Register(()=>Kill(p))) {
            var log=p.StandardError.ReadToEndAsync();
            try {
                var src=p.StandardOutput.BaseStream;
                if(pending!=null && pending.Length>0) {
                    int n=pending.Length;
                    var b=new byte[n]; Read(src,b,n,ct);
                    float[] x=new float[n/4],y=new float[n/4];
                    Buffer.BlockCopy(pending,0,x,0,n); Buffer.BlockCopy(b,0,y,0,n);
                    for(int i=0;i<x.Length;i+=2) {
                        double alpha=(i+1.0)*Math.PI/(2*x.Length);
                        float l=(float)Math.Cos(alpha),r=(float)Math.Sin(alpha);
                        x[i]=l*x[i]+r*y[i]; x[i+1]=l*x[i+1]+r*y[i+1];
                    }
                    Buffer.BlockCopy(x,0,b,0,n); output.Write(b,0,n);
                }
                long remain=a.Length-a.Overlap-tail;
                var chunk=new byte[131072];
                while(remain>0) {
                    int frames=(int)Math.Min(remain,chunk.Length/8);
                    Read(src,chunk,frames*8,ct); output.Write(chunk,0,frames*8);
                    remain-=frames;
                    progress(a.Start+a.Length-remain-tail);
                }
                pending=new byte[tail*8];
                Read(src,pending,pending.Length,ct);
                src.CopyTo(Stream.Null);
                Check(p,log.Result,ct);
            } finally { Kill(p); }
        }
    }
    public static void Render(List<Part> parts,string file,CancellationToken ct,Action<long,int> report) {
        long total=parts.Last().Start+parts.Last().Length;
        string filter="afade=t=in:ss=0:ns=240,afade=t=out:ss="+(total-960)+":ns=960,aresample=96000,alimiter=limit=0.77:attack=5:release=80:level=false:latency=true,aresample=48000,apad=whole_len="+total+",atrim=end_sample="+total;
        using(var p=Open("-v error -filter_threads 1 -f f32le -ar 48000 -ac 2 -i pipe:0 -af "+filter+" -c:a pcm_s24le -f wav -n "+Q(file),true))
        using(ct.Register(()=>Kill(p))) {
            var log=p.StandardError.ReadToEndAsync();
            try {
                byte[] tail=null;
                for(int i=0;i<parts.Count;i++) {
                    int len=i+1<parts.Count?(int)parts[i+1].Overlap:0;
                    WritePart(parts[i],len,ref tail,p.StandardInput.BaseStream,ct,frames=>report(frames,i));
                }
                p.StandardInput.BaseStream.Close();
                Check(p,log.Result,ct);
            } catch(Exception e) {
                ct.ThrowIfCancellationRequested();
                if(p.HasExited && p.ExitCode!=0 && log.Result.Length>0) throw new IOException(log.Result,e);
                throw;
            } finally { Kill(p); }
        }
        if(new FileInfo(file).Length<total*6) throw new IOException("Mix file is incomplete.");
    }
    public static double[] Wave(string path,long frames) {
        var peaks=new double[1200];
        using(var stream=File.OpenRead(path))
        using(var r=new BinaryReader(stream)) {
            stream.Position=12;
            while(stream.Position<stream.Length-8) {
                string id=Encoding.ASCII.GetString(r.ReadBytes(4)); uint size=r.ReadUInt32();
                if(id=="data") {
                    if(size!=frames*6) throw new Exception("Unexpected WAV duration.");
                    var buf=new byte[6*1024];
                    for(int i=0;i<peaks.Length;i++) {
                        long pos=stream.Position;
                        stream.Position=pos+(frames*i/peaks.Length)*6;
                        int n=stream.Read(buf,0,buf.Length); int peak=0;
                        for(int j=2;j<n;j+=3) peak=Math.Max(peak,Math.Abs((int)(sbyte)buf[j]));
                        peaks[i]=Math.Sqrt(peak/128.0); stream.Position=pos;
                    }
                    return peaks;
                }
                stream.Position+=size+(size%2);
            }
        }
        throw new IOException("Invalid WAV header.");
    }
}
}
