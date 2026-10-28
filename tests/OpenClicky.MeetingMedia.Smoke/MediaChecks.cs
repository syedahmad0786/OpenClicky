using System.Diagnostics;
using OpenClicky.App.Meetings;
var folder=Path.GetFullPath(args.Length>0?args[0]:"media-fixtures");Directory.CreateDirectory(folder);
void Check(bool b,string name){if(!b)throw new Exception(name);Console.WriteLine("PASS "+name);}
async Task Exec(string exe,params string[] a){var pi=new ProcessStartInfo(exe){UseShellExecute=false,RedirectStandardError=true,RedirectStandardOutput=true};foreach(var s in a)pi.ArgumentList.Add(s);using var p=Process.Start(pi)!;var err=p.StandardError.ReadToEndAsync();var output=p.StandardOutput.ReadToEndAsync();await p.WaitForExitAsync();Console.WriteLine(await output);Console.WriteLine("EXIT "+p.ExitCode+" "+Path.GetFileName(exe));if(p.ExitCode!=0)throw new Exception(await err);}
// Negative tests use only injected fake process callbacks, never a real process.
var one=Path.Combine(folder,"audio-mic.wav");File.WriteAllBytes(one,[1,2,3]);
foreach(var device in new[]{"dshow","gdigrab","wasapi","avfoundation","alsa","v4l2","lavfi"}){bool rejected=false;try{MeetingMediaFinalizer.Guard(folder,new[]{"-f",device,"-i",one});}catch(ArgumentException){rejected=true;}Check(rejected,"reject device "+device);}
foreach(var bad in new[]{"https://example.test/x.wav",Path.Combine(folder,"..","escape.wav"),@"\\server\media.wav"}){bool rejected=false;try{MeetingMediaFinalizer.Owned(folder,bad);}catch{rejected=true;}Check(rejected,"reject nonowned source");}
var fail=new MeetingMediaFinalizer((a,t)=>throw new IOException("fake failure"));var failed=await fail.FinalizeAsync(folder,new[]{one},null,default);Check(failed.Error!=null&&File.Exists(one),"failed mix retains source");
var v=Path.Combine(folder,"video.mp4");File.WriteAllBytes(v,[1,2,3]);int calls=0;var muxFail=new MeetingMediaFinalizer((a,t)=>{if(++calls==2)throw new IOException();File.WriteAllBytes(a[^1],[1,2,3]);return Task.CompletedTask;});var mf=await muxFail.FinalizeAsync(folder,new[]{one},v,default);Check(mf.Error!=null&&mf.Video==v&&mf.Audio!=null&&File.Exists(v),"failed mux preserves video and mixed audio");
var cancel=new MeetingMediaFinalizer((a,t)=>throw new OperationCanceledException());bool cancelled=false;try{await cancel.FinalizeAsync(folder,new[]{one},v,default);}catch(OperationCanceledException){cancelled=true;}Check(cancelled&&!File.Exists(Path.Combine(folder,"final.partial.mp4")),"cancel cleans partial");
Check(MeetingMediaRange.Parse("bytes=2-4",10)==(2L,3L,206),"bounded range");Check(MeetingMediaRange.Parse("bytes=-3",10)==(7L,3L,206),"suffix range");bool badRange=false;try{MeetingMediaRange.Parse("bytes=20-30",10);}catch{badRange=true;}Check(badRange,"reject unsatisfiable range");
// Only synthetic lavfi sources in this fixture generator; production rejects lavfi.
var ff=MeetingMediaFinalizer.Encoder;var two=Path.Combine(folder,"audio-system.wav");
await Exec(ff,"-y","-v","error","-f","lavfi","-i","sine=frequency=440:duration=2","-c:a","pcm_s16le",one);
await Exec(ff,"-y","-v","error","-f","lavfi","-i","sine=frequency=880:duration=2","-c:a","pcm_s16le",two);
await Exec(ff,"-y","-v","error","-f","lavfi","-i","color=c=blue:s=160x90:r=10:d=2","-c:v","libx264","-pix_fmt","yuv420p",v);
var finalizer=new MeetingMediaFinalizer();var result=await finalizer.FinalizeAsync(folder,new[]{one,two},v,default);Check(result.Error==null&&result.Audio!=null&&result.Video!.EndsWith("final.mp4"),"synthetic video and two track finalization");
await Exec(Path.Combine(Path.GetDirectoryName(ff)!,"ffprobe.exe"),"-v","error","-show_streams","-show_format","-of","json",result.Video!);
var bytes=File.ReadAllBytes(result.Audio!);var data=System.Text.Encoding.ASCII.GetString(bytes).IndexOf("data");var samples=new List<double>();for(int i=data+8;i+1<bytes.Length;i+=2)samples.Add(BitConverter.ToInt16(bytes,i)/32768.0);
double Energy(int freq){double re=0,im=0;for(int i=0;i<samples.Count;i++){re+=samples[i]*Math.Cos(2*Math.PI*freq*i/16000);im+=samples[i]*Math.Sin(2*Math.PI*freq*i/16000);}return Math.Sqrt(re*re+im*im)/samples.Count;}
Check(Energy(440)>0.01&&Energy(880)>0.01,"both frequencies present in canonical transcription audio");
var audioOnly=await finalizer.FinalizeAsync(folder,new[]{one,two},null,default);Check(audioOnly.Error==null&&audioOnly.Audio!=null&&audioOnly.Video==null,"audio only");var screenOnly=await finalizer.FinalizeAsync(folder,Array.Empty<string>(),v,default);Check(screenOnly.Error==null&&screenOnly.Audio==null&&screenOnly.Video==v,"screen only no transcription audio");Console.WriteLine("ALL MEDIA CHECKS PASS");
