using System.Text.Json;
namespace OpenClicky.Core.Browser;
public enum OwnedPageOperation { Snapshot, Extract, Click, Fill, Scroll, Back }
/// <summary>Trusted native host only; no script or global active-tab API.</summary>
public interface IOwnedBrowserAutomationHost
{
 Task<Guid> OpenAsync(string workspace, CancellationToken token);
 Task<BrowserReply> NavigateAsync(string workspace, Guid tab, string url, CancellationToken token);
 Task<BrowserReply> ApplyAsync(string workspace, Guid tab, OwnedPageOperation operation, JsonElement args, CancellationToken token);
 Task CloseAsync(string workspace, Guid tab);
}
/// <summary>One immutable job/workspace transport. Wrap in the existing ChromeBridgeSession approval gate.</summary>
public sealed class OwnedBrowserAutomationBridge(IOwnedBrowserAutomationHost host, string task, string owner, string workspace) : IBrowserBridge, IAsyncDisposable
{
 private readonly SemaphoreSlim gate = new(1,1);
 private readonly Dictionary<int,Guid> tabs = new();
 private readonly CancellationTokenSource stopped = new();
 private int tracking, ended, next;
 public bool IsConnected => Volatile.Read(ref ended)==0;
 public IDisposable TrackTask(string id) {
  if(id!=task || !IsConnected || Interlocked.CompareExchange(ref tracking,1,0)!=0) throw new InvalidOperationException("Transport cannot be rebound.");
  return new Lease(this);
 }
 public async Task<BrowserReply> SendAsync(BrowserCommand c, TimeSpan timeout, CancellationToken token) {
  if(c.Task!=task || c.Owner!=owner || Volatile.Read(ref tracking)!=1) return new(false,"Foreign job identity.");
  if(c.Op=="end") { await DisposeAsync(); return new(true,"Owned tabs closed."); }
  if(!IsConnected) return new(false,"Job ended.");
  using var limit=CancellationTokenSource.CreateLinkedTokenSource(token,stopped.Token); limit.CancelAfter(timeout);
  await gate.WaitAsync(limit.Token);
  try {
   if(!IsConnected) return new(false,"Job ended.");
   var a=c.Args;
   if(a.TryGetProperty("workspaceId",out _) || a.TryGetProperty("workspace",out _)) return new(false,"Workspace is frozen.");
   if(c.Op=="tabs") return new(true,JsonSerializer.Serialize(tabs.Keys.Select(id=>new {tabId=id})));
   if(c.Op=="open") {
    var url=a.GetProperty("url").GetString()!;
    if(!Uri.TryCreate(url,UriKind.Absolute,out var u) || u.Scheme is not ("http" or "https") || u.UserInfo.Length!=0) return new(false,"HTTP(S) address required.");
    var tab=await host.OpenAsync(workspace,limit.Token); var id=++next; tabs.Add(id,tab);
    var reply=await host.NavigateAsync(workspace,tab,url,limit.Token); return reply with {Text=$"tabId={id}\n{reply.Text}"};
   }
   if(!a.TryGetProperty("tabId",out var n) || !n.TryGetInt32(out var tabId) || !tabs.TryGetValue(tabId,out var target)) return new(false,"Explicit job-owned tabId required; visible active page is not job context.");
   if(c.Op=="close") {await host.CloseAsync(workspace,target);tabs.Remove(tabId);return new(true,"Closed.");}
   var op=c.Op switch {"snapshot"=>OwnedPageOperation.Snapshot,"extract"=>OwnedPageOperation.Extract,"click"=>OwnedPageOperation.Click,"fill"=>OwnedPageOperation.Fill,"scroll"=>OwnedPageOperation.Scroll,"back"=>OwnedPageOperation.Back,_=>(OwnedPageOperation?)null};
   if(op is null) return new(false,"Unsupported owned-browser MVP operation.");
   return await host.ApplyAsync(workspace,target,op.Value,a,limit.Token);
  } finally {gate.Release();}
 }
 public async ValueTask DisposeAsync() {
  Interlocked.Exchange(ref ended,1); stopped.Cancel(); await gate.WaitAsync();
  try {foreach(var pair in tabs.ToArray()){await host.CloseAsync(workspace,pair.Value);tabs.Remove(pair.Key);}} finally {gate.Release();}
 }
 private sealed class Lease(OwnedBrowserAutomationBridge b):IDisposable {public void Dispose(){Interlocked.Exchange(ref b.ended,1);b.stopped.Cancel();}}
}
