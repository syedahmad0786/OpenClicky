using System.IO;
using System.Text.Json;
using NAudio.Wave;
using OpenClicky.App.Meetings;
using OpenClicky.Core.Meetings;
using OpenClicky.MeetingAudio;
namespace OpenClicky.App.SecretStore.Smoke;
internal static class MeetingWorkspaceCheck
{
 // Constructor-only native check: never Show, initialize WebView, enumerate or capture.
 // Parent dispatches on its existing STA entrypoint. This is not WebView navigation acceptance.
 internal static int RunNativeConstructionCheck()
 {
  var root=Path.Combine(Path.GetTempPath(),"meeting-window-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);
  try {
   var composition=new MeetingComposition(new MeetingStore(Path.Combine(root,"test.sqlite")),Path.Combine(root,"media"),()=>new("fixture",[],[]),_=>throw new Exception("capture forbidden"),new FakeFactory(),null);
   using var window=new MeetingWorkspaceWindow(composition,root,Path.Combine(root,"profile"));
   Require(!window.Visible&&!window.IsHandleCreated,"native construction stays hidden");
   Require(window.MinimumSize.Width==720,"native minimum bounds");
   Console.WriteLine("PASS hidden native construction only; WebView initialization/navigation not exercised"); return 0;
  } finally {Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(root,true);}
 }
 internal static async Task<int> RunAsync()
 {
  var root=Path.Combine(Path.GetTempPath(),"openclicky-meeting-fixture-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
  try {
   var store=new MeetingStore(Path.Combine(root,"fixture.sqlite"));
   var factory=new FakeFactory();
   var composition=new MeetingComposition(store,Path.Combine(root,"media"),()=>new("fixture-1",[],[new("fixture-mic","Synthetic microphone",AudioSourceKind.Microphone)]),_=>throw new Exception("VIDEO FORBIDDEN IN FIXTURE"),factory,new RecordedAudioTranscriber((_,_)=>Task.FromResult("ACTION: Verify source-linked notes.")));
   var bridge=new MeetingWorkspaceBridge(composition,_=>throw new Exception("DIALOG FORBIDDEN"),_=>throw new Exception("DIALOG FORBIDDEN"));
   var start=new MeetingStart("Synthetic meeting","fixture-1",null,"fixture-mic",null,true,true,true,true,14);
   string Envelope(string nonce,object payload)=>JsonSerializer.Serialize(new{version=1,nonce,requestId="fixture",command="startRecording",payload},MeetingWindowContracts.Json);
   await bridge.HandleAsync("https://evil.invalid",Envelope(bridge.Nonce,start));
   await bridge.HandleAsync(MeetingWindowContracts.Entry,Envelope("wrong",start));
   await bridge.HandleAsync(MeetingWindowContracts.Entry,new string('x',65537));
   Require(factory.Created==0,"bridge rejection before device factory");
   try {await composition.StartAsync(start with{SourceRevision="stale"}); throw new Exception("stale source accepted");} catch(ArgumentException){}
   await composition.StartAsync(start); Require(composition.CanStop,"stop available");
   try {await composition.StartAsync(start); throw new Exception("duplicate accepted");} catch(InvalidOperationException){}
   await composition.StopAsync(); await composition.ProcessingCompletion;
   Require(!composition.CanStop,"confirmed capture stop"); var record=store.List().Single();
   Require(record.State==MeetingState.Completed&&record.Segments.Count==1&&record.Notes.Count==1,"real SQLite transcript and extract");
   Require(record.Notes[0].SegmentId==record.Segments[0].Id,"linked source");
   Require(composition.MediaPath(record.Id)!=null,"retained media");
   var export=composition.Export(record.Id,record.Revision); Require(export.Contains("[source](#segment-"),"markdown source anchor");
   var removed=store.DeleteSource(record.Id,record.Segments[0].Id,record.Revision); Require(removed.Notes.Count==0&&removed.Segments.Count==0,"source-delete cascade");
   composition.Delete(removed.Id,removed.Revision); Require(store.Get(removed.Id)==null,"tombstone deletion");
   Console.WriteLine("PASS MeetingWorkspace fake capture -> real SQLite -> local WAV transcript -> extracts -> export -> source-delete; bridge origin/nonce/size; no UI/device/account calls"); return 0;
  } finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); Directory.Delete(root,true); }
 }
 static void Require(bool value,string name){if(!value) throw new Exception(name);}
 sealed class FakeFactory:IAudioSourceFactory
 {
  internal int Created;
  public IAudioSampleSource Create(AudioSourceDescriptor selected){Created++;return new FakeSource();}
 }
 sealed class FakeSource:IAudioSampleSource
 {
  public WaveFormat Format=>new(16000,16,1);
  public event Action<byte[],int>? Samples; public event Action<Exception?>? Stopped;
  public void Start(){var bytes=new byte[32000];for(int i=0;i<bytes.Length;i+=2){bytes[i]=0;bytes[i+1]=16;}Samples?.Invoke(bytes,bytes.Length);}
  public void Stop()=>Stopped?.Invoke(null); public void Dispose(){}
 }
}


