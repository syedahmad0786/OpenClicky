using System.IO;
using System.Text.Json;
namespace OpenClicky.App;

/// <summary>Best-effort private diagnostics for the explicit isolated mode. Never records user content.</summary>
internal sealed class UnifiedMvpLifetimeReceipt
{
    private readonly string runId = Guid.NewGuid().ToString("N");
    private readonly DateTimeOffset startedAt = DateTimeOffset.UtcNow;
    private readonly string file = Path.Combine(AppContext.BaseDirectory, $"unified-mvp-lifetime-{Environment.ProcessId}.json");
    private bool shutdownConfirmed;
    internal void Record(string phase)
    {
        if (phase == "shutdown-confirmed") shutdownConfirmed = true;
        try
        {
            var value = new { mode = "--unified-mvp", pid = Environment.ProcessId, runId, startedAt,
                observedAt = DateTimeOffset.UtcNow, phase, shutdownConfirmed };
            var temporary = file + ".partial";
            File.WriteAllText(temporary, JsonSerializer.Serialize(value));
            File.Move(temporary, file, overwrite: true);
        }
        catch { /* Diagnostics must never change capture, shutdown, or application behavior. */ }
    }
}
