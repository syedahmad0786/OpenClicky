using System.IO;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
namespace OpenClicky.App.Meetings;
internal sealed class MeetingWorkspaceWindow : Form
{
 readonly WebView2 web=new(){Dock=DockStyle.Fill}; readonly MeetingComposition composition; readonly MeetingWorkspaceBridge bridge;
 readonly string dist,profile;
 internal MeetingWorkspaceWindow(MeetingComposition composition,string distDirectory,string trustedProfileDirectory)
 {
  this.composition=composition; dist=Path.GetFullPath(distDirectory); profile=Path.GetFullPath(trustedProfileDirectory);
  Text="Recordings & meetings"; Size=new(1100,760); MinimumSize=new(720,500); Controls.Add(web);
  bridge=new(composition,id=>Task.FromResult(MessageBox.Show(this,"Delete this meeting and its retained media? This is not secure erasure.","Delete meeting",MessageBoxButtons.YesNo)==DialogResult.Yes),text=>{using var dialog=new SaveFileDialog{Filter="Markdown|*.md",FileName="meeting.md"}; if(dialog.ShowDialog(this)==DialogResult.OK) File.WriteAllText(dialog.FileName,text); return Task.CompletedTask;});
  Shown+=async(_,_)=>await InitializeAsync(); composition.Changed+=OnChanged;
  FormClosing+=(_,e)=>{ if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();} };
 }
 internal async Task InitializeAsync()
 {
  if(web.CoreWebView2!=null) return;
  var env=await CoreWebView2Environment.CreateAsync(null,profile); await web.EnsureCoreWebView2Async(env); var core=web.CoreWebView2!;
  core.Settings.AreHostObjectsAllowed=false; core.Settings.AreDevToolsEnabled=false; core.Settings.AreDefaultScriptDialogsEnabled=false;
  core.SetVirtualHostNameToFolderMapping("openclicky-meetings-ui.local",dist,CoreWebView2HostResourceAccessKind.DenyCors);
  core.NavigationStarting+=(_,e)=>e.Cancel=e.Uri!=MeetingWindowContracts.Entry;
  core.FrameNavigationStarting+=(_,e)=>e.Cancel=true; core.NewWindowRequested+=(_,e)=>e.Handled=true;
  core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
  core.DownloadStarting+=(_,e)=>e.Cancel=true;
  await core.AddScriptToExecuteOnDocumentCreatedAsync("window.__OPENCLICKY_WINDOW__="+JsonSerializer.Serialize(new{version=1,kind="meetings",nonce=bridge.Nonce})+";");
  core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
  core.WebResourceRequested+=(_,e)=> {
   var uri=new Uri(e.Request.Uri);
   if(uri.GetLeftPart(UriPartial.Authority)!=MeetingWindowContracts.Origin) {e.Response=env.CreateWebResourceResponse(null,403,"Denied","");return;}
   if(uri.AbsolutePath.StartsWith("/media/",StringComparison.Ordinal)) {
    try {var parts=uri.AbsolutePath[7..].Split('/');if(parts.Length>2||uri.Query!="")throw new IOException();var path=composition.MediaPath(parts[0],parts.Length==2?parts[1]:null);if(path==null)throw new IOException();var length=new FileInfo(path).Length;var range=e.Request.Headers.Contains("Range")?e.Request.Headers.GetHeader("Range"):null;try{var r=MeetingMediaRange.Parse(range,length);var headers="Content-Type: "+(path.EndsWith(".wav")?"audio/wav":"video/mp4")+"\r\nAccept-Ranges: bytes\r\nContent-Length: "+r.Length+(r.Status==206?"\r\nContent-Range: bytes "+r.Start+"-"+(r.Start+r.Length-1)+"/"+length:"");e.Response=env.CreateWebResourceResponse(new MeetingMediaRange.Slice(File.OpenRead(path),r.Start,r.Length),r.Status,r.Status==206?"Partial Content":"OK",headers);}catch(ArgumentException){e.Response=env.CreateWebResourceResponse(null,416,"Range Not Satisfiable","Content-Range: bytes */"+length);}}
    catch {e.Response=env.CreateWebResourceResponse(null,404,"Unavailable","");}
   }
  };
  core.WebMessageReceived+=async(_,e)=> { var result=await bridge.HandleAsync(e.Source,e.WebMessageAsJson); if(!IsDisposed&&web.CoreWebView2!=null) web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(result,MeetingWindowContracts.Json)); };
  core.Navigate(MeetingWindowContracts.Entry);
 }
 void OnChanged() {if(IsDisposed||!IsHandleCreated) return; BeginInvoke((Action)(()=>{if(web.CoreWebView2!=null) web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{version=1,kind="state",state=composition.State()},MeetingWindowContracts.Json));}));}
 protected override void Dispose(bool disposing) {if(disposing) composition.Changed-=OnChanged; base.Dispose(disposing);}
}

