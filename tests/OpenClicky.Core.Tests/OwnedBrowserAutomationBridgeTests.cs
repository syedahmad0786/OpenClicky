using System.Text.Json;
using OpenClicky.Core.Agent;
using OpenClicky.Core.Browser;
using OpenClicky.Providers;
namespace OpenClicky.Core.Tests;
public sealed class OwnedBrowserAutomationBridgeTests
{
 static JsonElement A(object x)=>JsonSerializer.SerializeToElement(x);
 sealed class Host:IOwnedBrowserAutomationHost {
  public List<string> Calls=new();public HashSet<Guid> Tabs=new();
  public Task<Guid> OpenAsync(string w,CancellationToken t){Calls.Add(w+":open");var id=Guid.NewGuid();Tabs.Add(id);return Task.FromResult(id);}
  public Task<BrowserReply> NavigateAsync(string w,Guid id,string url,CancellationToken t){Calls.Add(w+":navigate");return Task.FromResult(new BrowserReply(true,"synthetic"));}
  public Task<BrowserReply> ApplyAsync(string w,Guid id,OwnedPageOperation op,JsonElement a,CancellationToken t){Assert.Contains(id,Tabs);Calls.Add(w+":"+op);return Task.FromResult(new BrowserReply(true,"synthetic snapshot"));}
  public Task CloseAsync(string w,Guid id){Calls.Add(w+":close");Tabs.Remove(id);return Task.CompletedTask;}
 }
 sealed class Broker(bool allow):IChromeActionBroker {public int Calls;public Task<bool> ApproveAsync(ActionRequest r,CancellationToken t){Calls++;return Task.FromResult(allow);}}
 [Fact] public async Task ExistingApprovalDenialNeverTouchesHost(){
  var h=new Host();await using var b=new OwnedBrowserAutomationBridge(h,"t","o","w");var broker=new Broker(false);
  var s=new ChromeBridgeSession(b,broker,AgentAccessMode.ConfirmEach,new("t","o","title","blue"),[],null);
  Assert.True((await s.CallAsync("browser",A(new{op="open",url="https://synthetic.invalid",rationale="test"}),default)).IsError);
  Assert.Empty(h.Calls);Assert.Equal(1,broker.Calls);await s.EndAsync(true,default);
 }
 [Fact] public async Task FrozenWorkspaceActionsAndCleanupUseExistingSession(){
  var h=new Host();await using var b=new OwnedBrowserAutomationBridge(h,"t","o","w");var broker=new Broker(true);
  var s=new ChromeBridgeSession(b,broker,AgentAccessMode.ConfirmEach,new("t","o","title","blue"),[],null);
  Assert.False((await s.CallAsync("browser",A(new{op="open",url="https://synthetic.invalid",rationale="test"}),default)).IsError);
  Assert.False((await s.CallAsync("browser",A(new{op="snapshot",tabId=1}),default)).IsError);
  Assert.False((await s.CallAsync("browser",A(new{op="click",tabId=1,@ref="e1",rationale="test"}),default)).IsError);
  Assert.True((await s.CallAsync("browser",A(new{op="snapshot",tabId=1,workspaceId="other"}),default)).IsError);
  Assert.True((await s.CallAsync("browser",A(new{op="snapshot",tabId=2}),default)).IsError);
  Assert.True((await s.CallAsync("browser",A(new{op="snapshot"}),default)).IsError);
  Assert.Equal(2,broker.Calls);Assert.All(h.Calls,x=>Assert.StartsWith("w:",x));
  await s.EndAsync(false,default);Assert.Empty(h.Tabs);Assert.False(b.IsConnected);
  Assert.True((await s.CallAsync("browser",A(new{op="snapshot",tabId=1}),default)).IsError);
 }
 [Fact] public async Task StopForeignIdentityAndNoRebinding(){
  var h=new Host();await using var b=new OwnedBrowserAutomationBridge(h,"t","o","w");using var lease=b.TrackTask("t");
  var c=new BrowserCommand("open","other","o","title","blue",[],null,A(new{url="https://synthetic.invalid"}));
  Assert.False((await b.SendAsync(c,TimeSpan.FromSeconds(1),default)).Ok);Assert.Empty(h.Calls);
  await b.SendAsync(c with{Task="t"},TimeSpan.FromSeconds(1),default);
  await b.DisposeAsync();Assert.Empty(h.Tabs);Assert.Throws<InvalidOperationException>(()=>b.TrackTask("t"));
  Assert.False((await b.SendAsync(c with{Task="t"},TimeSpan.FromSeconds(1),default)).Ok);
 }
 [Fact] public async Task PreviewRemainsReadOnly(){
  var h=new Host();await using var b=new OwnedBrowserAutomationBridge(h,"t","o","w");var s=new ChromeBridgeSession(b,new Broker(true),AgentAccessMode.Preview,new("t","o","title","blue"),[],null);
  Assert.True((await s.CallAsync("browser",A(new{op="open",url="https://synthetic.invalid",rationale="test"}),default)).IsError);Assert.Empty(h.Calls);await s.EndAsync(true,default);
 }
}
