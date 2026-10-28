using System.Diagnostics;
using System.Speech.Synthesis;
using System.Speech.AudioFormat;
using System.Text.Json;
using NAudio.Wave;
using OpenClicky.App.Meetings;
using OpenClicky.Core.Dictation;
using OpenClicky.Core.Meetings;
using OpenClicky.MeetingAudio;
namespace OpenClicky.App;

// Explicit CLI only. Never called from normal construction or default tests.
internal static class UnifiedSpeechPipelineSmoke
{
    const string Text = "This is a synthetic meeting for a local software test. No real people are present. Decision: We will use blue folders for the imaginary library. Action: Alex will label the blue folders on Friday. This concludes the synthetic meeting.";
    internal static async Task<int> RunAsync()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "synthetic-meeting-evidence", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        using var log = new StreamWriter(Path.Combine(folder, "result.log")) { AutoFlush = true };
        UnifiedWorkspaceServices? service = null;
        using var runtime = new LocalWhisperRuntime();
        var before = Process.GetProcessesByName("ffmpeg").Select(p => { using(p) return p.Id; }).ToHashSet();
        try
        {
            var model = new[] { WhisperModels.SmallEnglish, WhisperModels.English, WhisperModels.Multilingual }.FirstOrDefault(LocalWhisperModel.IsAvailable);
            if (model == null) { log.WriteLine("BLOCKED: no installed model; no download attempted."); return 2; }
            log.WriteLine("MODEL: " + LocalWhisperModel.PathOnDisk(model));
            if (!File.Exists(MeetingMediaFinalizer.Encoder)) { log.WriteLine("BLOCKED: canonical finalizer encoder absent."); return 2; }
            var wav = Path.Combine(folder, "synthetic.wav");
            using (var voice = new SpeechSynthesizer())
            {
                var local = voice.GetInstalledVoices().FirstOrDefault(v => v.Enabled && v.VoiceInfo.Name.StartsWith("Microsoft ", StringComparison.Ordinal) && v.VoiceInfo.Culture.Name.StartsWith("en-", StringComparison.Ordinal));
                if (local == null) { log.WriteLine("BLOCKED: no enabled local Microsoft English desktop voice."); return 2; }
                voice.SelectVoice(local.VoiceInfo.Name);
                log.WriteLine("VOICE: " + local.VoiceInfo.Name);
                // File output is configured BEFORE Speak. No playback/output device is opened.
                voice.SetOutputToWaveFile(wav, new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
                voice.Speak(Text);
            }
            File.WriteAllText(Path.Combine(folder, "fixture-text.txt"), Text);
            var fake = new FixtureFactory(wav);
            var descriptor = new AudioSourceDescriptor("synthetic-file-only", "Synthetic fixture, not a microphone", AudioSourceKind.Microphone);
            service = new UnifiedWorkspaceServices(Path.Combine(folder, "store"), folder, runtime,
                () => new MeetingSources("synthetic-v1", [], [descriptor]), fake,
                _ => throw new InvalidOperationException("Screen capture forbidden"));
            service.RefreshSources();
            var meeting = service.Meetings;
            await meeting.StartAsync(new("Synthetic pipeline acceptance", "synthetic-v1", null, descriptor.Id, null, true, true, true, true, 14)).WaitAsync(TimeSpan.FromSeconds(10));
            await meeting.StopAsync().WaitAsync(TimeSpan.FromSeconds(15));
            await meeting.ProcessingCompletion.WaitAsync(TimeSpan.FromMinutes(4));
            var state = JsonSerializer.SerializeToElement(meeting.State());
            File.WriteAllText(Path.Combine(folder, "state.json"), state.GetRawText());
            Require(state.GetProperty("capture").GetProperty("state").GetString() == "stopped" && !meeting.CanStop, "Capture not stopped");
            Require(state.GetProperty("processing").GetProperty("state").GetString() == "complete", "Composition processing did not complete: " + state);
            var saved = new MeetingStore(Path.Combine(folder, "store", "meetings.db")).List().Single();
            Require(saved.State == MeetingState.Completed && saved.Consent != null && saved.Origin == MeetingOrigin.Local, "Invalid persisted lifecycle");
            Require(saved.Segments.Count > 0 && saved.Notes.Count == saved.Segments.Count, "Missing stored transcript/notes");
            foreach (var note in saved.Notes)
                Require(note.SessionId == saved.Id && saved.Segments.Any(s => s.Id == note.SegmentId && s.Text == note.Text), "Note source linkage failed");
            var transcript = string.Join("\n", saved.Segments.Select(s => s.Text));
            File.WriteAllText(Path.Combine(folder, "stored-record.json"), JsonSerializer.Serialize(saved, new JsonSerializerOptions { WriteIndented = true }));
            File.WriteAllText(Path.Combine(folder, "stored-notes.md"), meeting.Export(saved.Id, saved.Revision));
            log.WriteLine("TRANSCRIPT: " + transcript);
            log.WriteLine($"COVERAGE: {saved.Segments.Count} fixed-window segment(s), {saved.Notes.Count} verbatim source-linked note(s), {saved.Notes.Count(n => n.IsAction)} explicit sentence-cue action candidate(s). No semantic decision/action extraction claim.");
            Require(saved.Notes.Count(n => n.IsAction) == 1, "Expected one explicit-cue action candidate");
            Require(transcript.Contains("blue", StringComparison.OrdinalIgnoreCase) && transcript.Contains("Friday", StringComparison.OrdinalIgnoreCase), "Synthetic decision/action content not recognized");
            Require(fake.Created == 1 && fake.Source is { Running: false, Disposed: true, StopCount: 1 }, "Fixture capture owner still active");
            Require(File.Exists(meeting.MediaPath(saved.Id, "playback.wav")), "Canonical playback missing");
            Require(await service.ConfirmShutdownAsync().WaitAsync(TimeSpan.FromSeconds(15)), "Shutdown not confirmed");
            service.Dispose(); service = null;
            Require(!runtime.IsDisposed && runtime.IsWarmFor(model), "Shared borrowed runtime was not used");
            var lingering = Process.GetProcessesByName("ffmpeg").Where(p => !before.Contains(p.Id)).ToArray();
            try { Require(lingering.Length == 0, "New ffmpeg process remains after completion"); }
            finally { foreach (var p in lingering) p.Dispose(); }
            log.WriteLine("PASS: canonical consent/start/stop/finalize/local inference/store/reopen/export; fake source disposed; no new ffmpeg remains. Exit 0.");
            return 0;
        }
        catch (Exception e) { log.WriteLine("FAIL: " + e); return 1; }
        finally
        {
            if (service != null)
            {
                try { if (await service.ConfirmShutdownAsync().WaitAsync(TimeSpan.FromSeconds(20))) service.Dispose(); }
                catch (Exception e) { log.WriteLine("CLEANUP FAILURE: " + e); }
            }
        }
    }
    static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    sealed class FixtureFactory(string path) : IAudioSourceFactory
    {
        public int Created;
        public FixtureSource? Source;
        public IAudioSampleSource Create(AudioSourceDescriptor selected)
        {
            Require(selected.Id == "synthetic-file-only", "Unexpected source");
            Require(++Created == 1, "Multiple capture owners");
            return Source = new FixtureSource(path);
        }
    }
    sealed class FixtureSource(string path) : IAudioSampleSource
    {
        public WaveFormat Format => new(16000, 16, 1);
        public event Action<byte[], int>? Samples;
        public event Action<Exception?>? Stopped;
        public bool Running, Disposed;
        public int StopCount;
        public void Start()
        {
            Running = true;
            using var reader = new WaveFileReader(path);
            Require(reader.WaveFormat.SampleRate == 16000 && reader.WaveFormat.Channels == 1 && reader.WaveFormat.BitsPerSample == 16, "Unexpected fixture format");
            var buffer = new byte[3200];
            int count;
            while ((count = reader.Read(buffer, 0, buffer.Length)) > 0) Samples?.Invoke(buffer, count);
        }
        public void Stop() { StopCount++; Running = false; Stopped?.Invoke(null); }
        public void Dispose() { Disposed = true; Running = false; }
    }
}
