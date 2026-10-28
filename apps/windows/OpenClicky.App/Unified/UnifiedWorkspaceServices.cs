using System.Security.Cryptography;
using System.Text;
using OpenClicky.App.Meetings;
using OpenClicky.Core.Dictation;
using OpenClicky.Core.OwnedBrowser;
using OpenClicky.Core.Meetings;
using OpenClicky.MeetingAudio;
using OpenClicky.Recording;
namespace OpenClicky.App;

/// <summary>One process-owned composition. Runtime is borrowed; windows never own capture.</summary>
internal sealed partial class UnifiedWorkspaceServices : IDisposable
{
    internal readonly OwnedBrowserStore BrowserStore;
    internal readonly MeetingStore MeetingStore;
    internal readonly MeetingComposition Meetings;
    internal readonly string Root, Dist;
    private readonly Func<MeetingSources> enumerate;
    private MeetingSources sources = new("not-refreshed", [], []);
    private OwnedBrowserWindow? browser;
    private MeetingWorkspaceWindow? meetings;
    private bool shutdownConfirmed;
    internal string CapabilityMessage { get; }
    internal UnifiedWorkspaceServices(string root, string dist, LocalWhisperRuntime runtime,
        Func<MeetingSources>? sourceEnumeration = null, IAudioSourceFactory? audioFactory = null,
        Func<RecordingRequest, Task<RecordingSession>>? videoStart = null)
    {
        Root = Path.GetFullPath(root); Dist = Path.GetFullPath(dist);
        Directory.CreateDirectory(Root);
        BrowserStore = new(Root);
        MeetingStore = new(Path.Combine(Root, "meetings.db"));
        var factory = audioFactory ?? new WasapiAudioSourceFactory(); // construction does not touch hardware
        var encoder = ResolveEncoder();
        enumerate = sourceEnumeration ?? (() => EnumerateSources((WasapiAudioSourceFactory)factory, encoder != null));
        var model = new[] { WhisperModels.SmallEnglish, WhisperModels.English, WhisperModels.Multilingual }.FirstOrDefault(LocalWhisperModel.IsAvailable);
        RecordedAudioTranscriber? transcription = model == null ? null : new(runtime, model, new(model.Multilingual ? "auto" : "en", null));
        CapabilityMessage = (encoder == null ? "Screen recording unavailable: trusted ffmpeg missing. " : "") +
            (model == null ? "Local transcription unavailable: verified local model required. " : "Local model integrity is verified before inference. ") + "Refresh recording sources explicitly before consent.";
        Meetings = new(MeetingStore, Path.Combine(Root, "media"), () => sources,
            videoStart ?? (encoder == null ? _ => Task.FromException<RecordingSession>(new InvalidOperationException("Trusted ffmpeg unavailable.")) : new FfmpegRecorder(encoder, Path.Combine(Root, "encoder-output")).StartAsyncForUnified), factory, transcription, RefreshSources);
    }
    internal static string? ResolveEncoder()
    {
        // Trusted application-owned deployment location first; no PATH search or page-controlled executable.
        var packaged = Path.Combine(AppContext.BaseDirectory, "tools", "ffmpeg.exe");
        var development = @"C:\Users\ahmad\AppData\Local\Microsoft\WinGet\Packages\Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe\ffmpeg-8.1-full_build\bin\ffmpeg.exe";
        foreach (var candidate in new[] { packaged, development })
            if (File.Exists(candidate) && (File.GetAttributes(candidate) & FileAttributes.ReparsePoint) == 0) return candidate;
        return null;
    }
    internal static MeetingSources EnumerateSources(WasapiAudioSourceFactory factory, bool screenAvailable)
    {
        var screens = screenAvailable ? Screen.AllScreens.Select(s => new MeetingScreen(s.DeviceName, s.DeviceName,
            new ScreenRectangle(s.Bounds.X, s.Bounds.Y, s.Bounds.Width / 2 * 2, s.Bounds.Height / 2 * 2))).ToArray() : [];
        var audio = factory.ListActiveEndpoints(AudioSourceKind.Microphone).Concat(factory.ListActiveEndpoints(AudioSourceKind.RenderLoopback)).OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
        return new(SourceRevision(screens, audio), screens, audio);
    }
    internal static string SourceRevision(IReadOnlyList<MeetingScreen> screens, IReadOnlyList<AudioSourceDescriptor> audio) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new {
            screens = screens.OrderBy(x => x.Id, StringComparer.Ordinal), audio = audio.OrderBy(x => x.Kind).ThenBy(x => x.Id, StringComparer.Ordinal) }))));
    internal void RefreshSources() { if (Meetings.CanStop) throw new InvalidOperationException("Stop capture before refreshing sources."); sources = enumerate(); }
    internal void ShowBrowser() { if (browser == null || browser.IsDisposed) browser = new(BrowserStore, Dist, Path.Combine(Root, "browser-ui")); browser.Show(); browser.Activate(); }
    internal void ShowMeetings() { if (meetings == null || meetings.IsDisposed) meetings = new(Meetings, Dist, Path.Combine(Root, "meetings-ui")); meetings.Show(); meetings.Activate(); }
    internal async Task<bool> ConfirmShutdownAsync() { shutdownConfirmed = await Meetings.ConfirmShutdownAsync(); return shutdownConfirmed; }
    public void Dispose()
    {
        if (!shutdownConfirmed) throw new InvalidOperationException("Await confirmed capture shutdown before disposal.");
        meetings?.Dispose(); browser?.Dispose(); BrowserStore.Dispose();
    }
}
internal static class UnifiedEncoderExtensions
{
    internal static Task<RecordingSession> StartAsyncForUnified(this FfmpegRecorder recorder, RecordingRequest request) => recorder.StartAsync(request);
}

