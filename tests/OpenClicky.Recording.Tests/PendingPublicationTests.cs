using OpenClicky.Recording;
using Xunit;
public class PendingPublicationTests
{
 [Fact] public async Task CompletionIsInitializedDuringSynchronousCleanupAndEntryRemoved()
 {
  var files = new InspectFiles(); var fake = new FakeLauncher();
  var owner = new PendingRecordingTermination(fake.Process, Task.CompletedTask, null, files, "unused", TimeSpan.FromMilliseconds(30));
  Assert.True(files.Initialized); Assert.True((await owner.Completion).ProcessExited);
  Assert.DoesNotContain(owner, PendingRecordingTermination.Active);
 }
 sealed class InspectFiles : IRecordingFiles
 {
  public bool Initialized;
  public long Length(string p) => 1;
  public void Publish(string a,string b) { }
  public void Delete(string p) { Initialized = PendingRecordingTermination.Active.All(x => x.Completion != null); }
 }
}
