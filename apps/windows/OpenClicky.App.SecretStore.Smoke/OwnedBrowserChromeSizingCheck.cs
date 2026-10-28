using System.IO;
using System.Text.Json;
using Microsoft.Web.WebView2.WinForms;
using OpenClicky.App;
using OpenClicky.Core.OwnedBrowser;

// Hidden local chrome only. No Show, input, devices, accounts or public navigation.
internal static class OwnedBrowserChromeSizingCheck
{
    internal static int Run(string dist)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        var exit = 1;
        var thread = new Thread(() =>
        {
            using var context = new ApplicationContext();
            using var timer = new System.Windows.Forms.Timer { Interval = 25 };
            timer.Tick += async (_, _) =>
            {
                timer.Stop();
                try { await CheckAsync(dist).WaitAsync(TimeSpan.FromSeconds(60)); exit = 0; }
                catch (Exception e) { Console.WriteLine("FAIL owned chrome sizing: " + e); }
                finally { context.ExitThread(); }
            };
            timer.Start(); Application.Run(context);
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join(); return exit;
    }

    private static async Task CheckAsync(string dist)
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OpenClicky-Unified-MVP", "verification", "chrome-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var store = new OwnedBrowserStore(Path.Combine(root, "store"));
            using var window = new OwnedBrowserWindow(store, dist, Path.Combine(root, "trusted-ui"));
            _ = window.Handle;
            await window.InitializeAsync();
            var layout = window.Controls.OfType<TableLayoutPanel>().Single();
            var view = (WebView2)layout.GetControlFromPosition(0, 0)!;
            for (var i = 0; i < 200; i++)
            {
                if (await view.CoreWebView2.ExecuteScriptAsync("document.readyState==='complete' && !!document.querySelector('.browser-status-row')") == "true") break;
                await Task.Delay(50);
            }
            Check(await view.CoreWebView2.ExecuteScriptAsync("document.readyState==='complete' && !!document.querySelector('.browser-status-row')") == "true", "trusted chrome fully loaded");
            window.PerformLayout();
            var expected = (int)Math.Ceiling(120d * window.DeviceDpi / 96d);
            Check(view.ClientSize.Height == expected,
                $"initial DPI {window.DeviceDpi}: native chrome {view.ClientSize.Height}px, expected {expected}px");
            var json = await view.CoreWebView2.ExecuteScriptAsync("JSON.stringify({dpr:devicePixelRatio,inner:innerHeight,footer:document.querySelector('.browser-status-row').getBoundingClientRect().bottom,chrome:document.querySelector('.browser-chrome').getBoundingClientRect().height})");
            using var bounds = JsonDocument.Parse(JsonSerializer.Deserialize<string>(json)!);
            var b = bounds.RootElement;
            Check(b.GetProperty("footer").GetDouble() <= b.GetProperty("inner").GetDouble() + .5,
                "status row fits trusted viewport");
            Check(Math.Abs(view.ClientSize.Height - b.GetProperty("chrome").GetDouble() * b.GetProperty("dpr").GetDouble()) <= 1,
                "CSS chrome and native row agree");
            Check(layout.GetControlFromPosition(0, 1)!.Top == view.Bottom, "content starts below the complete chrome");
            Check(!view.CoreWebView2.Settings.IsZoomControlEnabled && !view.CoreWebView2.Settings.IsPinchZoomEnabled,
                "trusted chrome user zoom disabled");
            Check(Math.Abs(view.ZoomFactor - 1) < .0001, "trusted chrome initializes at host zoom one");
            var zoomEvents = 0;
            view.ZoomFactorChanged += (_, _) => zoomEvents++;
            view.ZoomFactor = 1.25;
            await Task.Delay(150);
            Console.WriteLine($"ZOOM_DIAGNOSTIC host-value={view.ZoomFactor} user-events={zoomEvents}");
            // ICoreWebView2Controller documents that host assignments do not raise this event.
            // This probes SDK semantics, not a claim that native host code is untrusted.
            Check(Math.Abs(view.ZoomFactor - 1.25) < .0001 && zoomEvents == 0,
                "SDK host zoom assignment does not publish a user zoom event");
            view.ZoomFactor = 1;
            Check(Math.Abs(view.ZoomFactor - 1) < .0001, "fixture restores the fixed trusted host zoom");
            Check(!window.Visible && Application.HighDpiMode == HighDpiMode.PerMonitorV2,
                "hidden fixture and PerMonitorV2 awareness");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            for (var i = 0; i < 100 && Directory.Exists(root); i++)
            {
                GC.Collect(); GC.WaitForPendingFinalizers();
                try { Directory.Delete(root, true); }
                catch (IOException) { await Task.Delay(100); }
                catch (UnauthorizedAccessException) { await Task.Delay(100); }
            }
            Check(!Directory.Exists(root), "owned fixture profile cleaned");
        }
    }
    private static void Check(bool passed, string evidence)
    {
        if (!passed) throw new InvalidOperationException(evidence);
        Console.WriteLine("PASS " + evidence);
    }
}
