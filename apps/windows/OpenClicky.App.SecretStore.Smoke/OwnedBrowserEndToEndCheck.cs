using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using OpenClicky.App;
using OpenClicky.Core;
using OpenClicky.Core.Agent;
using OpenClicky.Core.Browser;
using OpenClicky.Core.OwnedBrowser;
using OpenClicky.Providers;

// Dedicated synthetic harness only. Never Show, SendInput, public URLs or user profiles.
internal static class OwnedBrowserEndToEndCheck
{
 internal static int RunMeetingConstruction() {
  var exit=1; var thread=new Thread(()=>{try {exit=OpenClicky.App.SecretStore.Smoke.MeetingWorkspaceCheck.RunNativeConstructionCheck();}catch(Exception e){Console.WriteLine(e);}});
  thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();return exit;
 }
 internal static int Run() {
  var exit=1;var thread=new Thread(()=>{
   using var context=new ApplicationContext();using var timer=new System.Windows.Forms.Timer{Interval=25};
   timer.Tick+=async(_,_)=>{timer.Stop();try{await Journey().WaitAsync(TimeSpan.FromSeconds(75));exit=0;}catch(Exception e){Console.WriteLine("FAIL "+e);}finally{context.ExitThread();}};
   timer.Start();Application.Run(context);
  });thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();return exit;
 }
 static void Check(bool ok,string step){if(!ok)throw new InvalidOperationException(step);Console.WriteLine("PASS "+step);}
 sealed class FixtureBroker(bool allow):IChromeActionBroker {
  public int Calls;public Task<bool> ApproveAsync(ActionRequest request,CancellationToken token){Calls++;return Task.FromResult(allow);}
 }
 static async Task Journey() {
  var root=Path.Combine(Path.GetTempPath(),"OpenClicky-owned-e2e-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  var cores=new List<CoreWebView2>();var intercepted=0;
  try {
   using var store=new OwnedBrowserStore(Path.Combine(root,"store"));var workspace=store.CreateWorkspace(Guid.NewGuid().ToString("N"),"Synthetic only");
   void Fixture(CoreWebView2 core){
    cores.Add(core);core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
    core.WebResourceRequested+=(_,e)=>{
     intercepted++;var allowed=e.Request.Uri=="https://fixture.invalid/journey";
     const string html="<!doctype html><title>Owned journey</title><input aria-label='Fixture text'><button onclick=\"document.querySelector('output').textContent='clicked:'+document.querySelector('input').value\">Apply fixture</button><output>untouched</output>";
     e.Response=core.Environment.CreateWebResourceResponse(new MemoryStream(Encoding.UTF8.GetBytes(allowed?html:"Blocked")),allowed?200:403,"Fixture","Content-Type: text/html; charset=utf-8\r\nContent-Security-Policy: default-src 'none'; script-src 'unsafe-inline'");
    };
   }
   // Trusted chrome isn't initialized: native content host is the integration subject.
   using var window=new OwnedBrowserWindow(store,root,Path.Combine(root,"chrome"),Fixture);_=window.Handle;var host=window.CreateAutomationHost();
   async Task<DesktopToolResult> Call(ChromeBridgeSession s,object a)=>await s.CallAsync("browser",JsonSerializer.SerializeToElement(a),default);
   string Text(DesktopToolResult r)=>string.Join("\n",r.Content.Select(x=>x.Text));
   async Task<JsonElement> Snap(ChromeBridgeSession s){
    for(var n=0;n<100;n++){
     var r=await Call(s,new{op="snapshot",tabId=1});
     if(!r.IsError){var j=JsonSerializer.Deserialize<JsonElement>(Text(r));if(j.GetProperty("title").GetString()=="Owned journey")return j;}
     await Task.Delay(50);
    }throw new TimeoutException("Fixture did not load");
   }
   await using(var deniedTransport=new OwnedBrowserAutomationBridge(host,"denied","fixture",workspace.Id)){
    var denied=new ChromeBridgeSession(deniedTransport,new FixtureBroker(false),AgentAccessMode.ConfirmEach,new("denied","fixture","Fixture","blue"),[],null);
    Check((await Call(denied,new{op="open",url="https://fixture.invalid/journey",rationale="fixture"})).IsError&&cores.Count==0&&store.List().Single().Tabs.Count==0,"denied mutation performs no native action");await denied.EndAsync(true,default);
   }
   await using var transport=new OwnedBrowserAutomationBridge(host,"allowed","fixture",workspace.Id);
   var session=new ChromeBridgeSession(transport,new FixtureBroker(true),AgentAccessMode.ConfirmEach,new("allowed","fixture","Fixture","blue"),[],null);
   Check(!(await Call(session,new{op="open",url="https://fixture.invalid/journey",rationale="fixture"})).IsError,"allowed fixture open");
   var first=await Snap(session);Check(first.GetProperty("elements").GetArrayLength()==2,"native snapshot discovers fixture refs");var token=first.GetProperty("snapshot").GetString();
   Check(!(await Call(session,new{op="fill",tabId=1,@ref="e1",snapshot=token,text="native-value",rationale="fixture"})).IsError,"allowed fill");
   Check(await cores[0].ExecuteScriptAsync("document.activeElement.getAttribute('aria-label')") == "\"Fixture text\"", "fill focuses actual fixture field");
   Check((await Call(session,new{op="click",tabId=1,@ref="e2",snapshot=token,rationale="fixture"})).IsError,"stale snapshot token rejected");
   var fresh=await Snap(session);
   Check(!(await Call(session,new{op="click",tabId=1,@ref="e2",snapshot=fresh.GetProperty("snapshot").GetString(),rationale="fixture"})).IsError,"allowed click");
   Check((await Snap(session)).GetProperty("text").GetString()!.Contains("clicked:native-value"),"DOM result verifies click and fill");
   await using var otherTransport=new OwnedBrowserAutomationBridge(host,"other","fixture",workspace.Id);
   var other=new ChromeBridgeSession(otherTransport,new FixtureBroker(true),AgentAccessMode.ConfirmEach,new("other","fixture","Other","blue"),[],null);
   Check((await Call(other,new{op="snapshot",tabId=1})).IsError,"cross-job tab rejected");
   await Call(other,new{op="open",url="https://fixture.invalid/journey",rationale="fixture"});await Snap(other);
   Check((await Call(other,new{op="click",tabId=1,@ref="e2",snapshot=fresh.GetProperty("snapshot").GetString(),rationale="fixture"})).IsError,"cross-job reference token rejected");
   Check(session.AccessSnapshot==AgentAccessMode.ConfirmEach&&!window.Visible&&intercepted>=2,"immutable access snapshot and hidden intercepted pages");
   await other.EndAsync(true,default);Check(!(await Call(session,new{op="close",tabId=1})).IsError,"explicit close");await session.EndAsync(true,default);
   Check(store.List().Single().Tabs.Count==0&&!transport.IsConnected&&!otherTransport.IsConnected,"job end cleanup removes owned tabs");
   Console.WriteLine("PASS owned-browser native bridge journey complete");
  }finally{
   cores.Clear();GC.Collect();GC.WaitForPendingFinalizers();Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
   for(var n=0;n<150&&Directory.Exists(root);n++){try{GC.Collect();GC.WaitForPendingFinalizers();foreach(var file in Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories)) File.SetAttributes(file,FileAttributes.Normal);Directory.Delete(root,true);}catch(IOException e){if(n==149)Console.WriteLine(e.Message);await Task.Delay(100);}catch(UnauthorizedAccessException e){if(n==149)Console.WriteLine(e.Message);await Task.Delay(100);}}
   Check(!Directory.Exists(root),"isolated fixture profile removed");
  }
 }
}



