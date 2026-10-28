using System.IO;
using NAudio.Wave;
using OpenClicky.App;
using OpenClicky.App.Meetings;
using OpenClicky.Core.Dictation;
using System.Speech.Synthesis;

internal static class RecordedTranscriptionCheck
{
    public static async Task<int> RunAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "OpenClicky-recorded-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var calls = 0;
            var lengths = new List<int>();
            var transcriber = new RecordedAudioTranscriber((samples, token) =>
            {
                token.ThrowIfCancellationRequested(); calls++; lengths.Add(samples.Length);
                Require(samples.All(float.IsFinite), "finite samples");
                return Task.FromResult("fixture sentence");
            }, new(WindowSeconds: 1));
            var source = Path.Combine(root, "stereo.wav");
            WriteWave(source, 48000, 2, 2.5, false);
            var windows = await transcriber.TranscribeAsync(source);
            Require(calls == 3 && lengths.Count == 3 && lengths[0] == 16000 && lengths[1] == 16000 && Math.Abs(lengths[2]-8000) <= 32, "bounded resampling/chunking calls="+calls+" lengths="+string.Join(",",lengths));
            Require(windows[0].Start == TimeSpan.Zero && windows[1].Start == TimeSpan.FromSeconds(1)
                && windows[2].End == TimeSpan.FromSeconds(lengths.Sum()/16000d) && windows[2].Text == "fixture sentence", "fixed source timestamps/text");
            Console.WriteLine("PASS stereo 48kHz -> mono 16kHz bounded windows, partial tail and fixed source ranges");
            var silent = Path.Combine(root, "silence.wav"); WriteWave(silent, 16000, 1, 1.25, true);
            var before = calls;
            var silence = await transcriber.TranscribeAsync(silent);
            Require(calls == before && silence.Count == 2 && silence.All(x => x.IsSilence && x.Text == ""), "silence skips inference");
            using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
            await Reject<OperationCanceledException>(() => transcriber.TranscribeAsync(source, cancelled.Token));
            foreach (var invalid in new[] { "relative.wav", "https://example.com/test.wav", @"\\server\share\file.wav", Path.Combine(root,"missing.wav") })
                await Reject<Exception>(() => transcriber.TranscribeAsync(invalid));
            var corrupt = Path.Combine(root, "corrupt.wav"); await File.WriteAllTextAsync(corrupt,"not wave");
            await Reject<Exception>(() => transcriber.TranscribeAsync(corrupt));
            var truncated = Path.Combine(root,"truncated.wav");
            File.Copy(source,truncated);
            using(var truncate = new FileStream(truncated,FileMode.Open,FileAccess.Write)) truncate.SetLength(truncate.Length-100);
            await Reject<InvalidDataException>(() => transcriber.TranscribeAsync(truncated));
            var unsupported = Path.Combine(root,"file.txt"); File.Copy(source, unsupported);
            await Reject<Exception>(() => transcriber.TranscribeAsync(unsupported));
            var sizeLimited = new RecordedAudioTranscriber((_, _) => { calls++; return Task.FromResult("bad"); }, new(MaxFileBytes: 100));
            await Reject<InvalidDataException>(() => sizeLimited.TranscribeAsync(source));
            var durationLimited = new RecordedAudioTranscriber((_, _) => { calls++; return Task.FromResult("bad"); }, new(MaxDurationSeconds: 1));
            await Reject<InvalidDataException>(() => durationLimited.TranscribeAsync(source));
            await Reject<ArgumentOutOfRangeException>(() => Task.FromResult(new RecordedAudioTranscriber((_, _) => Task.FromResult(""),new(WindowSeconds:31))));
            Require(calls == before, "invalid/cancelled sources never invoke model");
            using var midCancel = new CancellationTokenSource();
            var midCalls = 0;
            var cancelling = new RecordedAudioTranscriber((_, token) => { midCalls++; midCancel.Cancel(); return Task.FromResult("fixture"); },new(WindowSeconds:1));
            await Reject<OperationCanceledException>(() => cancelling.TranscribeAsync(source,midCancel.Token));
            Require(midCalls == 1,"cancellation prevents next window");
            var excessive = new RecordedAudioTranscriber((_, _) => Task.FromResult(new string('x', 17000)));
            await Reject<InvalidDataException>(() => excessive.TranscribeAsync(source));
            Console.WriteLine("PASS silence, cancellation, path/type/corrupt/file/duration/window/text limits and zero model calls on rejected input");
            var mp4 = Path.Combine(root,"synthetic.mp4");
            using(var wave = new WaveFileReader(source)) MediaFoundationEncoder.EncodeToAac(wave,mp4,128000);
            var mp4Windows = await transcriber.TranscribeAsync(mp4);
            Require(mp4Windows.Count >= 2 && mp4Windows.All(w => w.End > w.Start),"actual local MP4 decode");
            Console.WriteLine("PASS actual file-only synthetic AAC/MP4 via Media Foundation decoder and 16k mono pipeline");
            await RuntimeReuse(source);
            await RealCheck(root);
            return 0;
        }
        finally { Directory.Delete(root, recursive:true); }
    }

    private static async Task RuntimeReuse(string source)
    {
        var engine = new FixtureEngine();
        var loads = 0;
        using var runtime = new LocalWhisperRuntime((_,_) => Task.CompletedTask,_ => { loads++; return engine; });
        var first = new RecordedAudioTranscriber(runtime,WhisperModels.English,new("en",null));
        var second = new RecordedAudioTranscriber(runtime,WhisperModels.English,new("en",null));
        await Task.WhenAll(first.TranscribeAsync(source),second.TranscribeAsync(source));
        Require(loads == 1 && engine.Calls == 2 && engine.Maximum == 1,"borrowed runtime preserves single serialized engine");
        Require(!runtime.IsDisposed,"adapter does not dispose borrowed runtime");
        Console.WriteLine("PASS two adapters borrow one runtime, one load and serialized inference");
    }
    private sealed class FixtureEngine : ILocalWhisperEngine
    {
        private int _active;
        internal int Calls, Maximum;
        public async Task<string> TranscribeAsync(float[] samples,WhisperDecodeOptions options,CancellationToken token)
        {
            var active = Interlocked.Increment(ref _active); Maximum = Math.Max(Maximum,active); Calls++;
            try { await Task.Delay(20,token); return "fixture"; } finally { Interlocked.Decrement(ref _active); }
        }
        public void Dispose() { }
    }
    private static async Task RealCheck(string root)
    {
        if (!LocalWhisperModel.IsAvailable(WhisperModels.English))
        { Console.WriteLine("UNAVAILABLE real local Whisper check: existing English model absent; no download attempted."); return; }
        await LocalWhisperModel.VerifyAsync(WhisperModels.English,LocalWhisperModel.PathOnDisk(WhisperModels.English),CancellationToken.None);
        var wav = Path.Combine(root,"synthetic-sentence.wav");
        using (var speech = new SpeechSynthesizer())
        { speech.SetOutputToWaveFile(wav); speech.Speak("The quick brown fox jumps over the lazy dog."); }
        using var runtime = new LocalWhisperRuntime();
        var adapter = new RecordedAudioTranscriber(runtime,WhisperModels.English,new WhisperDecodeOptions("en",null));
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var result = await adapter.TranscribeAsync(wav,timeout.Token);
        var text = string.Join(" ",result.Select(x => x.Text));
        Require(text.Contains("fox",StringComparison.OrdinalIgnoreCase) && text.Contains("dog",StringComparison.OrdinalIgnoreCase),"real synthetic known sentence recognized");
        Console.WriteLine("PASS actual verified local Whisper on file-only synthetic sentence; fixed source ranges, not word timings: " + text);
    }
    private static void WriteWave(string path,int rate,int channels,double seconds,bool silence)
    {
        using var writer = new WaveFileWriter(path,new WaveFormat(rate,16,channels));
        for(var i=0;i<(int)(rate*seconds);i++)
            for(var ch=0;ch<channels;ch++) writer.WriteSample(silence ? 0 : (float)(0.2*Math.Sin(2*Math.PI*440*i/rate)));
    }
    private static async Task Reject<T>(Func<Task> action) where T:Exception
    { try { await action(); } catch(T) { return; } throw new InvalidOperationException("Expected rejection: " + typeof(T).Name); }
    private static void Require(bool value,string label) { if(!value) throw new InvalidOperationException(label); }
}
