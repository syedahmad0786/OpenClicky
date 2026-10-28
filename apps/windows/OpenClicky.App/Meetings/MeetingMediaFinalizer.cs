using System.Diagnostics;
using System.IO;
namespace OpenClicky.App.Meetings;
internal sealed record MeetingMediaResult(string? Audio,string? Video,string? Error);
internal sealed class MeetingMediaFinalizer
{
 internal const string Encoder=@"C:\Users\ahmad\AppData\Local\Microsoft\WinGet\Packages\Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe\ffmpeg-8.1-full_build\bin\ffmpeg.exe";
 readonly Func<IReadOnlyList<string>,CancellationToken,Task> run;
 internal MeetingMediaFinalizer(Func<IReadOnlyList<string>,CancellationToken,Task>? runner=null){run=runner??RunAsync;}
 internal static string Owned(string root,string file,bool exists=true){
 var p=Path.GetFullPath(file);root=Path.GetFullPath(root);
 if(!Path.IsPathFullyQualified(file)||p.StartsWith(@"\\")||p.IndexOf(':',2)>=0||!p.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Owned local file required.");
 for(var a=p;!string.IsNullOrEmpty(a);a=Path.GetDirectoryName(a))if((File.Exists(a)||Directory.Exists(a))&&(File.GetAttributes(a)&FileAttributes.ReparsePoint)!=0)throw new ArgumentException("Reparse path denied.");
 if(exists&&(!File.Exists(p)||new FileInfo(p).Length is <=0 or >1100000000))throw new IOException("Missing or oversized media.");return p;}
 internal static List<string> Arguments(string folder,IReadOnlyList<string> inputs,bool mux){
 if(inputs.Count<1||inputs.Count>2||mux&&inputs.Count!=2)throw new ArgumentException();
 var a=new List<string>{"-nostdin","-y","-hide_banner","-loglevel","error","-threads","1"};
 for(int i=0;i<inputs.Count;i++)a.AddRange(new[]{"-protocol_whitelist","file","-f",mux&&i==0?"mov":"wav","-i",Owned(folder,inputs[i])});
 if(mux)a.AddRange(new[]{"-map","0:v:0","-map","1:a:0","-c:v","copy","-c:a","aac","-b:a","128k","-movflags","+faststart"});
 else{if(inputs.Count==2)a.AddRange(new[]{"-filter_complex","[0:a][1:a]amix=inputs=2:duration=longest:normalize=1[a]","-map","[a]"});a.AddRange(new[]{"-vn","-ac","1","-ar","16000","-c:a","pcm_s16le"});}
 a.AddRange(new[]{"-t","1200","-fs",mux?"1100000000":"40000000","-f",mux?"mp4":"wav",Owned(folder,Path.Combine(folder,mux?"final.partial.mp4":"playback.partial.wav"),false)});return a;}
 internal static void Guard(string folder,IReadOnlyList<string> args){
 var flags=new HashSet<string>{"-nostdin","-y","-hide_banner","-vn"};
 var values=new Dictionary<string,string[]>{["-loglevel"]=["error"],["-threads"]=["1"],["-protocol_whitelist"]=["file"],["-f"]=["wav","mov","mp4"],["-map"]=["0:v:0","1:a:0","[a]"],["-c:v"]=["copy"],["-c:a"]=["aac","pcm_s16le"],["-b:a"]=["128k"],["-movflags"]=["+faststart"],["-ac"]=["1"],["-ar"]=["16000"],["-t"]=["1200"],["-fs"]=["1100000000","40000000"],["-filter_complex"]=["[0:a][1:a]amix=inputs=2:duration=longest:normalize=1[a]"]};
 for(int i=0;i<args.Count;i++){var x=args[i];if(flags.Contains(x))continue;if(x=="-i"){if(++i>=args.Count)throw new ArgumentException();Owned(folder,args[i]);continue;}if(values.TryGetValue(x,out var v)){if(++i>=args.Count||!v.Contains(args[i]))throw new ArgumentException("Unsafe option.");continue;}if(i!=args.Count-1)throw new ArgumentException();Owned(folder,x,false);}}
 internal async Task<MeetingMediaResult> FinalizeAsync(string folder,IReadOnlyList<string> tracks,string? video,CancellationToken token){
 if(tracks.Count>2)throw new ArgumentException();foreach(var t in tracks)Owned(folder,t);if(video!=null)Owned(folder,video);
 string? audio=null;await File.WriteAllTextAsync(Path.Combine(folder,"sources.json"),System.Text.Json.JsonSerializer.Serialize(new{tracks=tracks.Select(Path.GetFileName),video=video==null?null:Path.GetFileName(video),timing="Approximate common file start, not sample-perfect synchronization or diarization."}),token);
 try{if(tracks.Count>0){var a=Arguments(folder,tracks,false);Guard(folder,a);await run(a,token);audio=Path.Combine(folder,"playback.wav");File.Move(Owned(folder,Path.Combine(folder,"playback.partial.wav")),audio,true);}
 if(video!=null&&audio!=null){var a=Arguments(folder,new[]{video,audio},true);Guard(folder,a);await run(a,token);var final=Path.Combine(folder,"final.mp4");File.Move(Owned(folder,Path.Combine(folder,"final.partial.mp4")),final,true);video=final;}File.Delete(Path.Combine(folder,"finalization-error.txt"));return new(audio,video,null);
 }catch(OperationCanceledException){throw;}catch{const string error="Media finalization failed. Original video and audio tracks remain available separately.";File.WriteAllText(Path.Combine(folder,"finalization-error.txt"),error);return new(audio,video,error);}finally{File.Delete(Path.Combine(folder,"playback.partial.wav"));File.Delete(Path.Combine(folder,"final.partial.mp4"));}}
 static async Task RunAsync(IReadOnlyList<string> args,CancellationToken token){token.ThrowIfCancellationRequested();Guard(Path.GetDirectoryName(args[^1])!,args);var info=new ProcessStartInfo(Encoder){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};foreach(var a in args)info.ArgumentList.Add(a);using var p=new Process{StartInfo=info};p.Start();var drain=Task.Run(async()=>{var b=new char[1024];while(await p.StandardError.ReadAsync(b)>0){}});using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromMinutes(2));try{await p.WaitForExitAsync(timeout.Token);await drain;if(p.ExitCode!=0)throw new IOException("Encoder failed.");}catch{if(!p.HasExited)p.Kill(true);await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));await drain.WaitAsync(TimeSpan.FromSeconds(5));throw;}}
}
