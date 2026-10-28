using OpenClicky.MeetingAudio;
using OpenClicky.App.Meetings;
namespace OpenClicky.App;
internal static class UnifiedCompositionSmoke
{
    internal static async Task<int> RunAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "OpenClicky-UnifiedSmoke-" + Guid.NewGuid().ToString("N"));
        try
        {
            var calls = 0;
            using var runtime = new LocalWhisperRuntime((_, _) => throw new Exception("Model accessed"), _ => throw new Exception("Model loaded"));
            var service = new UnifiedWorkspaceServices(root, root, runtime,
                () => { calls++; return new("fake", [], []); }, new NoAudio(), _ => throw new Exception("Encoder started"));
            if (calls != 0) throw new Exception("Constructor enumerated sources");
            _ = service.Meetings.State(); _ = service.Meetings.State();
            if (calls != 0) throw new Exception("State enumerated sources");
            service.RefreshSources(); if (calls != 1) throw new Exception("Refresh not explicit");
            if (UnifiedWorkspaceServices.SourceRevision([], []) != UnifiedWorkspaceServices.SourceRevision([], [])) throw new Exception("Unstable revision");
            if (!await service.ConfirmShutdownAsync()) throw new Exception("Idle shutdown failed");
            service.Dispose();
            if (runtime.IsDisposed) throw new Exception("Borrowed runtime disposed");
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "unified-smoke.log"), "PASS: constructor/state no enumeration, explicit refresh, stable hash, confirmed idle shutdown, borrowed runtime. No GUI/hardware/input/provider/model load.\n");
            return 0;
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "unified-smoke.log"), "FAIL: " + e); return 1; }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
    private sealed class NoAudio : IAudioSourceFactory
    {
        public IAudioSampleSource Create(AudioSourceDescriptor selected) => throw new Exception("Hardware accessed");
    }
}
