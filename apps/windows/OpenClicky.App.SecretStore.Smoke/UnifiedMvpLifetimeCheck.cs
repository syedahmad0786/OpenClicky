using System.IO;
using OpenClicky.App;

// Explicit visible check only, launched by the parent after fresh desktop-idle checks.
// Own synthetic profile; source enumeration throws before any device access.
internal static class UnifiedMvpLifetimeCheck
{
    internal static int Run(string dist)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        var exit = 1;
        var shutdownConfirmed = false;
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OpenClicky-Unified-MVP", "verification", "lifetime-" + Guid.NewGuid().ToString("N"));
        var thread = new Thread(() =>
        {
            var enumerations = 0;
            using var context = new UnifiedMvpApplicationContext(root, dist,
                phase => Console.WriteLine("LIFETIME " + phase),
                () => { enumerations++; throw new InvalidOperationException("Device enumeration forbidden in lifetime fixture."); });
            using var timer = new System.Windows.Forms.Timer { Interval = 25 };
            timer.Tick += async (_, _) =>
            {
                timer.Stop();
                try
                {
                    var windows = Application.OpenForms.Cast<Form>().Where(f => f is OwnedBrowserWindow || f.Text == "Recordings & meetings").ToArray();
                    Check(windows.Length == 2, "canonical isolated context opened both native windows");
                    await windows.OfType<OwnedBrowserWindow>().Single().InitializeAsync();
                    foreach (var window in windows) window.Text += " (synthetic lifetime check)";
                    await Task.Delay(1000);
                    foreach (var window in windows) window.WindowState = FormWindowState.Minimized;
                    await Task.Delay(1000);
                    Check(Application.MessageLoop && !context.ShutdownCompleted, "minimize preserves application lifetime");
                    foreach (var window in windows) window.Close();
                    await Task.Delay(1000);
                    Check(Application.MessageLoop && !context.ShutdownCompleted, "closing or hiding workspaces preserves tray lifetime");
                    Check(enumerations == 0, "zero recording-source enumeration calls");
                    exit = 0;
                }
                catch (Exception e) { Console.WriteLine("FAIL isolated lifetime: " + e); }
                finally { context.ExitThread(); } // canonical consent-aware shutdown, never forced termination
            };
            timer.Start(); Application.Run(context);
            if (!context.ShutdownCompleted) { exit = 1; Console.WriteLine("FAIL shutdown was not confirmed"); }
            else Console.WriteLine("PASS canonical idle shutdown confirmed and message loop exited");
            shutdownConfirmed = context.ShutdownCompleted;
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
        // The context, timer closure and disposed WebView wrappers are out of their UI
        // scope before collecting handles. Never remove a profile after uncertain teardown.
        if (shutdownConfirmed)
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            for (var i = 0; i < 100 && Directory.Exists(root); i++)
            {
                GC.Collect(); GC.WaitForPendingFinalizers();
                try { Directory.Delete(root, true); }
                catch (IOException) { Thread.Sleep(100); }
                catch (UnauthorizedAccessException) { Thread.Sleep(100); }
            }
            if (Directory.Exists(root)) { exit = 1; Console.WriteLine("FAIL fixture profile cleanup pending"); }
            else Console.WriteLine("PASS owned lifetime fixture profile cleaned");
        }
        return exit;
    }
    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
        Console.WriteLine("PASS " + message);
    }
}
