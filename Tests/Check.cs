using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using Mixdeck;
class Check {
 static void Main(string[] args) {
  var ct=CancellationToken.None;
  Audio.Tool=Path.GetFullPath(@"Tools\ffmpeg.exe");
  var songs=args.Skip(2).Select(s=>Audio.Analyze(s,ct)).ToList();
  foreach(var s in songs) Console.WriteLine("{0} {1} {2} LUFS",s.Title,s.Frames,s.LU);
  long duration=long.Parse(args[1])*Audio.Hz;
  for(int i=0;i<500;i++) {
    int n=1+(i%30);
    var test=Planner.Pick(songs,Audio.Hz*n,Audio.Hz*2,i%2==0?n:0,-20,null,true);
    if(test.Last().Start+test.Last().Length!=Audio.Hz*n || test.Any(t=>t.Length>t.Song.Frames || t.Overlap>t.Length)) throw new Exception("Length mismatch");
    if(i%2==0 && test.Count!=n) throw new Exception("Wrong count");
  }
  var plan=Planner.Pick(songs,duration,Audio.Hz*2,0,-20,null,true);
  foreach(var p in plan) Console.WriteLine("{0} {1} {2} {3}",p.Title,p.Start,p.Length,p.Gain);
  Audio.Render(plan,args[0],ct,(a,i)=>{});
  var wave=Audio.Wave(args[0],duration);
  var result=Audio.Analyze(args[0],ct);
  Console.WriteLine("Result: {0} frames, {1} LUFS, max draw {2}",result.Frames,result.LU,wave.Max());
  if(result.Frames!=duration || Math.Abs(result.LU+20)>1.0) throw new Exception("Bad output");
 }
}
