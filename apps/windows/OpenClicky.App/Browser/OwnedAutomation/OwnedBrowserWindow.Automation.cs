using System.Text.Json;
using OpenClicky.Core;
using OpenClicky.Core.Browser;
namespace OpenClicky.App;
internal sealed partial class OwnedBrowserWindow
{
 internal IOwnedBrowserAutomationHost CreateAutomationHost() => new AutomationHost(this);
 private sealed class AutomationHost(OwnedBrowserWindow w):IOwnedBrowserAutomationHost
 {
  private readonly HashSet<Guid> owned=new();
  private Task<T> Ui<T>(Func<Task<T>> action) {
   var done=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
   if(w.IsDisposed || !w.IsHandleCreated) return Task.FromException<T>(new InvalidOperationException("Window unavailable."));
   w.BeginInvoke(async ()=>{try{done.SetResult(await action());}catch(Exception e){done.SetException(e);}});return done.Task;
  }
  private OwnedBrowserTab Require(string workspace,Guid id) {
   if(w.ending || !owned.Contains(id) || !w.tabs.TryGetValue(id,out var tab) || tab.WorkspaceId!=workspace || !w.store.List().Any(x=>x.Id==workspace && x.Tabs.Any(t=>t.Id==id))) throw new InvalidOperationException("Stale or foreign tab.");return tab;
  }
  public Task<Guid> OpenAsync(string workspace,CancellationToken token)=>Ui(async ()=>{
   token.ThrowIfCancellationRequested();var metadata=w.store.OpenTab(workspace,"about:blank");var tab=new OwnedBrowserTab(workspace,metadata,w.Changed);
   owned.Add(tab.Id);w.tabs.Add(tab.Id,tab);w.content.Controls.Add(tab.View);tab.View.Visible=false;
   try{await tab.InitializeAsync(w.store.GetProfileDirectory(workspace),w.fixture);token.ThrowIfCancellationRequested();}catch{Close(workspace,tab.Id);throw;}
   w.Publish();return tab.Id;
  });
  public Task<BrowserReply> NavigateAsync(string workspace,Guid id,string url,CancellationToken token)=>Ui(()=>{
   token.ThrowIfCancellationRequested();Require(workspace,id).View.CoreWebView2.Navigate(url);return Task.FromResult(new BrowserReply(true,"Navigation requested; snapshot after loading."));
  });
  public Task<BrowserReply> ApplyAsync(string workspace,Guid id,OwnedPageOperation op,JsonElement args,CancellationToken token)=>Ui(async ()=>{
   token.ThrowIfCancellationRequested();var tab=Require(workspace,id);
   if(tab.Loading)return new BrowserReply(false,"Page loading; retry snapshot.");
   if(op==OwnedPageOperation.Back){if(tab.View.CoreWebView2.CanGoBack)tab.View.CoreWebView2.GoBack();return new BrowserReply(true,"Back requested.");}
   var result=await tab.View.CoreWebView2.ExecuteScriptAsync(OwnedPageScripts.Build(op,args));token.ThrowIfCancellationRequested();Require(workspace,id);
   var text=JsonSerializer.Deserialize<string>(result)??"ERROR: no result";return new BrowserReply(!text.StartsWith("ERROR:",StringComparison.Ordinal),text);
  });
  private void Close(string workspace,Guid id){
   if(!owned.Contains(id))return;
   if(w.tabs.TryGetValue(id,out var tab)&&tab.WorkspaceId!=workspace)throw new InvalidOperationException("Foreign workspace.");
   // Manual closure may already have removed metadata and the native view.
   if(w.store.List().Any(x=>x.Id==workspace&&x.Tabs.Any(t=>t.Id==id)))w.store.CloseTab(workspace,id);
   if(w.tabs.Remove(id,out var removed))removed.Dispose();owned.Remove(id);if(w.activeTab==id)w.activeTab=null;w.Publish();
  }
  public async Task CloseAsync(string workspace,Guid id){if(w.IsDisposed){if(owned.Remove(id)&&w.store.List().Any(x=>x.Id==workspace&&x.Tabs.Any(t=>t.Id==id)))w.store.CloseTab(workspace,id);return;}await Ui(()=>{Close(workspace,id);return Task.FromResult(true);});}
 }
}
