using System.IO;
using System.Text.Json;
using OpenClicky.Core.Meetings;
using OpenClicky.MeetingAudio;
using OpenClicky.Recording;
namespace OpenClicky.App.Meetings;
internal sealed partial class MeetingComposition
{
 readonly MeetingStore store;
 readonly Func<MeetingSources> catalog;
 readonly Func<RecordingRequest, Task<RecordingSession>> videoStart;
 readonly IAudioSourceFactory audioFactory;
 readonly RecordedAudioTranscriber? transcriber;
 readonly string root;
 readonly SemaphoreSlim lifecycle = new(1,1);
 RecordingSession? video; CaptureGroup? audio; MeetingSession? active;
 MeetingStart? consent; CancellationTokenSource? processingCancel; Task processingTask = Task.CompletedTask;
 string capture = "idle", processing = "not-requested", message = "", error = "";
 string? selected;
 public event Action? Changed;
 internal MeetingComposition(MeetingStore store, string ownedMediaRoot, Func<MeetingSources> catalog,
  Func<RecordingRequest, Task<RecordingSession>> videoStart, IAudioSourceFactory audioFactory, RecordedAudioTranscriber? transcriber)
 { this.store=store; root=Path.GetFullPath(ownedMediaRoot); this.catalog=catalog; this.videoStart=videoStart; this.audioFactory=audioFactory; this.transcriber=transcriber; Directory.CreateDirectory(root); }
 internal bool CanStop => capture is "starting" or "recording" or "stopping" or "unknown";
 void Notify() => Changed?.Invoke();
 string Folder(string id) => Path.Combine(root,id);
 internal string? MediaPath(string id) { if(store.Get(id)==null) return null; var p=Path.Combine(Folder(id),"playback.wav"); if(File.Exists(p)) return p; p=Path.Combine(Folder(id),"video.mp4"); return File.Exists(p)?p:null; }
 internal void Select(string id) { if(store.Get(id)==null) throw new InvalidOperationException(); selected=id; Notify(); }
 internal async Task StartAsync(MeetingStart request)
 {
  await lifecycle.WaitAsync();
  try {
   if(CanStop) throw new InvalidOperationException("Capture already active or unknown.");
   var s=catalog();
   if(request.SourceRevision!=s.Revision || !request.ParticipantNoticeAcknowledged || !request.LocalProcessingAcknowledged || request.RetentionDays!=14 || string.IsNullOrWhiteSpace(request.Title)||request.Title.Length>200) throw new ArgumentException("Renew exact-source consent.");
   var screen=request.ScreenId==null?null:s.Screens.SingleOrDefault(x=>x.Id==request.ScreenId)??throw new ArgumentException("Screen unavailable.");
   var tracks=new List<AudioSourceDescriptor>();
   foreach(var pair in new[]{(request.MicrophoneId,AudioSourceKind.Microphone),(request.SystemAudioId,AudioSourceKind.RenderLoopback)}) if(pair.Item1!=null) tracks.Add(s.Audio.SingleOrDefault(x=>x.Id==pair.Item1&&x.Kind==pair.Item2)??throw new ArgumentException("Audio unavailable."));
   if(screen==null&&tracks.Count==0) throw new ArgumentException("Select a source.");
   if(!processingTask.IsCompleted) throw new InvalidOperationException("Finish or cancel processing first.");
   var now=DateTimeOffset.UtcNow; var id=Guid.NewGuid().ToString("N");
   var receipt=JsonSerializer.Serialize(new { request, screen, tracks },MeetingWindowContracts.Json);
   active=store.Save(new MeetingSession(id,request.Title,now,now.AddDays(14)).StartRecording(new(now,receipt)));
   selected=id; consent=request; capture="starting"; error=""; video=null; audio=null; Directory.CreateDirectory(Folder(id)); Notify();
   try {
    if(tracks.Count>0) { audio=new(audioFactory,tracks,Folder(id)); await audio.StartAsync(new(tracks.Select(x=>new SourceConsent(x.Id,x.Kind,true,true)).ToArray())); }
    if(screen!=null) video=await videoStart(new(true,screen.Rectangle,null,null,false,TimeSpan.FromMinutes(20),1_000_000_000));
    capture="recording"; Notify(); _=ObserveCaptureAsync(video,audio);
   } catch { capture="unknown"; error="Capture start failed; stop required."; Notify(); throw; }
  } finally { lifecycle.Release(); }
 }
 async Task ObserveCaptureAsync(RecordingSession? v,CaptureGroup? a)
 {
  try { var tasks=new List<Task>(); if(v!=null) tasks.Add(v.Completion); if(a!=null) tasks.Add(a.Completion); await Task.WhenAny(tasks); await StopAsync(); }
  catch { error="Capture supervision requires Stop."; Notify(); }
 }
 internal async Task StopAsync()
 {
  await lifecycle.WaitAsync();
  try {
   if(!CanStop) return; capture="stopping"; Notify();
   var vs=video?.StopAsync()??Task.CompletedTask; var ats=audio?.StopAsync();
   await vs; var ar=ats==null?null:await ats; var vr=video==null?null:await video.Completion;
   var exited=vr==null||vr.ProcessExited;
   if(!exited&&vr?.PendingTermination!=null) exited=(await vr.PendingTermination.RetryAsync()).ProcessExited;
   if(!exited||ar?.ConfirmedStopped==false) { capture="unknown"; error="Recording status unknown. Capture may still be running."; Notify(); return; }
   capture="stopped"; active=store.Save(active!.Complete());
   if(vr?.MediaPath is {} vp) File.Move(vp,Path.Combine(Folder(active.Id),"video.mp4"),true);
   if(ar!=null) MeetingAudioFiles.Mix(ar.Tracks,Path.Combine(Folder(active.Id),"playback.wav"));
   Notify();
   if(consent!.ProcessAfterStop) BeginProcessing(active.Id);
   else if(!consent.RetainMedia) DeleteMedia(active.Id);
  } catch { if(capture!="stopped") capture="unknown"; error="Stop or media processing failed; inspect capture status."; Notify(); throw; }
  finally { lifecycle.Release(); }
 }
 internal void BeginProcessing(string id)
 {
  if(CanStop || !processingTask.IsCompleted) throw new InvalidOperationException("Capture or processing active.");
  if(transcriber==null) throw new InvalidOperationException("Local transcription is not configured.");
  var record=store.Get(id)??throw new InvalidOperationException(); var media=MediaPath(id)??throw new InvalidOperationException("No retained media.");
  processingCancel=new(); processing="queued"; processingTask=Task.Run(()=>ProcessAsync(record,media,processingCancel.Token)); Notify();
 }
 async Task ProcessAsync(MeetingSession record,string media,CancellationToken token)
 {
  try { processing="transcribing"; Notify(); var windows=await transcriber!.TranscribeAsync(media,token); token.ThrowIfCancellationRequested(); processing="extracting"; Notify();
   var next=new MeetingSession(record.Id,record.Title,record.CreatedAt,record.ExpiresAt,record.State,record.Consent,windows.Where(w=>!string.IsNullOrWhiteSpace(w.Text)).Select((w,i)=>new TranscriptSegment("segment-"+i,w.Start,w.End,w.Text)),revision:record.Revision,origin:record.Origin);
   token.ThrowIfCancellationRequested(); store.Save(next.ExtractNotes()); processing="complete";
  } catch(OperationCanceledException) { processing="cancelled"; } catch { processing="failed"; message="Local processing failed. Capture state is unchanged."; }
  finally { if(active?.Id==record.Id&&consent?.RetainMedia==false) DeleteMedia(record.Id); Notify(); }
 }
 internal async Task<bool> ConfirmShutdownAsync()
 {
  await StopAsync();
  if(CanStop) return false;
  CancelProcessing(); await processingTask;
  return !CanStop;
 }
 internal Task ProcessingCompletion=>processingTask;
 internal void CancelProcessing()=>processingCancel?.Cancel();
 internal string Export(string id,long revision) { var r=store.Get(id)??throw new InvalidOperationException(); if(r.Revision!=revision) throw new InvalidOperationException("Revision changed."); return MeetingExport.Markdown(r,DateTimeOffset.UtcNow); }
 internal void Delete(string id,long revision) { if(CanStop||!processingTask.IsCompleted) throw new InvalidOperationException("Stop capture and processing first."); var r=store.Get(id)??throw new InvalidOperationException(); if(r.Revision!=revision) throw new InvalidOperationException("Revision changed."); DeleteMedia(id); store.Delete(id); if(selected==id) selected=null; Notify(); }
 void DeleteMedia(string id) { var folder=Folder(id); if(Directory.Exists(folder)) foreach(var file in Directory.GetFiles(folder)) File.Delete(file); }
}

