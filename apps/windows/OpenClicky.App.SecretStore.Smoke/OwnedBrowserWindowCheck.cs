using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using OpenClicky.App;
using OpenClicky.Core.OwnedBrowser;

internal static class OwnedBrowserWindowCheck
{
    // Parent dispatch only. Never Show(), SendInput(), user profiles or public-site navigation.
    public static int Run()
    {
        var exit = 1;
        var thread = new Thread(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "OpenClicky-owned-fixture-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            using var context = new ApplicationContext();
            using var timer = new System.Windows.Forms.Timer { Interval = 50 };
            timer.Tick += async (_, _) =>
            {
                timer.Stop();
                try { await CheckAsync(root).WaitAsync(TimeSpan.FromSeconds(45)); exit = 0; Console.WriteLine("PASS owned-browser hidden isolated fixture"); }
                catch { Console.WriteLine("FAIL owned-browser hidden isolated fixture"); }
                finally { context.ExitThread(); }
            };
            timer.Start(); Application.Run(context);
            // Profiles may still be locked by the WebView2 process; never delete outside this fixture.
            try { Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join(); return exit;
    }
    private static async Task CheckAsync(string root)
    {
        using var store = new OwnedBrowserStore(Path.Combine(root, "store"));
        var workspace = store.CreateWorkspace(Guid.NewGuid().ToString("N"), "Fixture");
        var tab = store.OpenTab(workspace.Id, "https://fixture.invalid/one");
        using var form = new System.Windows.Forms.Form();
        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var messages = 0; var intercepted = 0;
        using var native = new OwnedBrowserTab(workspace.Id, tab, (_, _) => { });
        form.Controls.Add(native.View); _ = form.Handle; _ = native.View.Handle;
        await native.InitializeAsync(store.GetProfileDirectory(workspace.Id), core =>
        {
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += (_, e) =>
            {
                intercepted++;
                var html = "<!doctype html><title>Isolated fixture</title><script>try{chrome.webview.postMessage({command:'createWorkspace'});}catch{};document.body?.setAttribute('data-test','ok');</script>fixture";
                var body = new MemoryStream(Encoding.UTF8.GetBytes(html));
                e.Response = core.Environment.CreateWebResourceResponse(body, e.Request.Uri.StartsWith("https://fixture.invalid/", StringComparison.Ordinal) ? 200 : 403, "Fixture", "Content-Type: text/html; charset=utf-8\r\nContent-Security-Policy: default-src 'none'; script-src 'unsafe-inline'");
            };
            core.WebMessageReceived += (_, _) => messages++;
            core.NavigationCompleted += (_, e) => { if (e.IsSuccess) loaded.TrySetResult(); else loaded.TrySetException(new InvalidOperationException()); };
        });
        await loaded.Task.WaitAsync(TimeSpan.FromSeconds(20));
        var core = native.View.CoreWebView2;
        if (messages != 0 || intercepted == 0 || core.Settings.IsWebMessageEnabled || core.Settings.AreHostObjectsAllowed) throw new InvalidOperationException();
        var bootstrap = await core.ExecuteScriptAsync("typeof window.__OPENCLICKY_WINDOW__");
        if (bootstrap != "\"undefined\"" || native.Snapshot().Title != "Isolated fixture") throw new InvalidOperationException();
        try { OwnedBrowserWindowContracts.Parse("https://fixture.invalid/one", JsonSerializer.Serialize(new { version = 1, nonce = "fixture", requestId = "r1", command = "ready", payload = new {} }), "fixture"); throw new InvalidOperationException(); }
        catch (ArgumentException) { }
        if (store.List().Count != 1 || store.List()[0].Tabs.Count != 1) throw new InvalidOperationException();
    }
}

