using System.IO;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using OpenClicky.Core.Dictation;

namespace OpenClicky.App.Meetings;

/// <summary>Fixed source-window ranges only. These are not word timings or speaker attribution.</summary>
internal sealed record RecordedAudioWindow(TimeSpan Start, TimeSpan End, string Text, bool IsSilence);

internal sealed record RecordedTranscriptionLimits(long MaxFileBytes = 512L * 1024 * 1024,
    int MaxDurationSeconds = 7200, int WindowSeconds = 30);

/// <summary>
/// Explicit, local-file-only transcription. Constructors never capture or load a model.
/// The runtime overload borrows the caller's runtime; it never owns/disposes it or creates another coordinator.
/// No transcript, source path or samples are logged. Callers must treat resulting text as untrusted data.
/// </summary>
internal sealed class RecordedAudioTranscriber
{
    private const int Rate = 16000;
    private readonly Func<float[], CancellationToken, Task<string>> _transcribe;
    private readonly RecordedTranscriptionLimits _limits;

    internal RecordedAudioTranscriber(LocalWhisperRuntime runtime, WhisperModelInfo model,
        WhisperDecodeOptions options, RecordedTranscriptionLimits? limits = null)
        : this((samples, token) => runtime.TranscribeAsync(model, samples, options, token), limits)
    { ArgumentNullException.ThrowIfNull(runtime); ArgumentNullException.ThrowIfNull(model); ArgumentNullException.ThrowIfNull(options); }

    internal RecordedAudioTranscriber(Func<float[], CancellationToken, Task<string>> transcribe,
        RecordedTranscriptionLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(transcribe);
        _transcribe = transcribe;
        _limits = limits ?? new();
        if (_limits.MaxFileBytes is < 1 or > 512L * 1024 * 1024
            || _limits.MaxDurationSeconds is < 1 or > 7200 || _limits.WindowSeconds is < 1 or > 30)
            throw new ArgumentOutOfRangeException(nameof(limits));
    }

    internal async Task<IReadOnlyList<RecordedAudioWindow>> TranscribeAsync(string absoluteLocalPath,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var path = ValidatePath(absoluteLocalPath);
        // Prevent new writers/deletion while both decoding passes consume this exact source.
        using var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (held.Length is 0 || held.Length > _limits.MaxFileBytes)
            throw new InvalidDataException("Audio file size exceeds the configured bound or is empty.");
        if (Path.GetExtension(path).Equals(".wav",StringComparison.OrdinalIgnoreCase)) ValidateWave(held, token);
        // Complete bounded preflight before any model call, including malformed tails and lying headers.
        var count = Preflight(path, token);
        var windows = new List<RecordedAudioWindow>();
        using var reader = Open(path);
        var samples = Mono16k(reader);
        long offset = 0;
        var totalText = 0;
        while (offset < count)
        {
            token.ThrowIfCancellationRequested();
            var window = new float[(int)Math.Min(_limits.WindowSeconds * Rate, count - offset)];
            Fill(samples, window, token);
            var silent = window.All(x => Math.Abs(x) <= 0.00001f);
            var text = silent ? "" : await _transcribe(window, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (text is null || text.Length > 16384 || (totalText += text.Length) > 2 * 1024 * 1024)
                throw new InvalidDataException("Transcription output exceeds the bounded text allowance.");
            windows.Add(new(TimeSpan.FromSeconds((double)offset / Rate),
                TimeSpan.FromSeconds((double)(offset + window.Length) / Rate), text.Trim(), silent));
            offset += window.Length;
        }
        return windows.AsReadOnly();
    }

    private static void ValidateWave(FileStream stream, CancellationToken token)
    {
        using var reader = new BinaryReader(stream,System.Text.Encoding.ASCII,leaveOpen:true);
        if (stream.Length < 12 || reader.ReadUInt32() != 0x46464952)
            throw new InvalidDataException("A RIFF WAV container is required.");
        var end = (long)reader.ReadUInt32()+8;
        if (end != stream.Length || reader.ReadUInt32() != 0x45564157)
            throw new InvalidDataException("Invalid or truncated WAV container.");
        var data = false;
        var format = false;
        while (stream.Position < end)
        {
            token.ThrowIfCancellationRequested();
            if (end-stream.Position < 8) throw new InvalidDataException("Truncated WAV chunk header.");
            var id = reader.ReadUInt32();
            var length = (long)reader.ReadUInt32();
            var next = stream.Position+length+(length & 1);
            if(next > end) throw new InvalidDataException("Truncated WAV chunk.");
            if(id == 0x20746d66) format = length >= 16;
            if(id == 0x61746164) data = length > 0;
            stream.Position = next;
        }
        if(!data || !format) throw new InvalidDataException("Missing WAV format or audio data.");
        stream.Position = 0;
    }

    private long Preflight(string path, CancellationToken token)
    {
        using var reader = Open(path);
        if (reader.TotalTime <= TimeSpan.Zero || reader.TotalTime > TimeSpan.FromSeconds(_limits.MaxDurationSeconds))
            throw new InvalidDataException("Audio duration exceeds the configured bound or is empty.");
        var samples = Mono16k(reader);
        var buffer = new float[4096];
        long count = 0;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var read = samples.Read(buffer, 0, buffer.Length);
            if (read == 0) break;
            count += read;
            if (count > (long)_limits.MaxDurationSeconds * Rate)
                throw new InvalidDataException("Decoded duration exceeds the configured bound.");
            for (var i = 0; i < read; i++)
                if (!float.IsFinite(buffer[i])) throw new InvalidDataException("Invalid decoded audio samples.");
        }
        if (count == 0) throw new InvalidDataException("No decoded audio samples.");
        return count;
    }

    private static AudioFileReader Open(string path)
    {
        // AudioFileReader uses WaveFileReader for WAV, MediaFoundationReader for MP4 on Windows.
        var reader = new AudioFileReader(path);
        if (reader.WaveFormat.Channels is < 1 or > 8 || reader.WaveFormat.SampleRate is < 8000 or > 192000)
        { reader.Dispose(); throw new InvalidDataException("Unsupported channel count or sample rate."); }
        return reader;
    }

    private static ISampleProvider Mono16k(AudioFileReader reader)
    {
        ISampleProvider mono = reader.WaveFormat.Channels == 1 ? reader : new Downmix(reader);
        return mono.WaveFormat.SampleRate == Rate ? mono : new WdlResamplingSampleProvider(mono, Rate);
    }

    private static void Fill(ISampleProvider samples, float[] window, CancellationToken token)
    {
        var offset = 0;
        while (offset < window.Length)
        {
            token.ThrowIfCancellationRequested();
            var read = samples.Read(window, offset, Math.Min(4096,window.Length-offset));
            if (read == 0) throw new InvalidDataException("Audio changed between validation and transcription.");
            for (var i = offset; i < offset + read; i++)
                if (!float.IsFinite(window[i])) throw new InvalidDataException("Invalid decoded audio samples.");
            offset += read;
        }
    }

    private static string ValidatePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || path.StartsWith(@"\\",StringComparison.Ordinal)
            || path.IndexOf(':', 2) >= 0) throw new ArgumentException("An absolute local drive file is required.",nameof(path));
        path = Path.GetFullPath(path);
        if (new DriveInfo(Path.GetPathRoot(path)!).DriveType != DriveType.Fixed)
            throw new ArgumentException("Only a fixed local drive is accepted.",nameof(path));
        if (!new[] {".wav", ".mp4"}.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("Only WAV and MP4 files are supported.",nameof(path));
        for (var item = path; !string.IsNullOrEmpty(item); item = Path.GetDirectoryName(item))
            if ((File.GetAttributes(item) & FileAttributes.ReparsePoint) != 0)
                throw new ArgumentException("Reparse-point sources are not accepted.",nameof(path));
        return path;
    }

    private sealed class Downmix(ISampleProvider source) : ISampleProvider
    {
        private readonly float[] _buffer = new float[4096 * source.WaveFormat.Channels];
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, 1);
        public int Read(float[] buffer,int offset,int count)
        {
            var channels = source.WaveFormat.Channels;
            var read = source.Read(_buffer,0,Math.Min(count,4096)*channels);
            if (read % channels != 0) throw new InvalidDataException("Incomplete audio frame.");
            var frames = read / channels;
            for(var i=0;i<frames;i++)
            {
                double sum = 0;
                for(var ch=0;ch<channels;ch++) sum += _buffer[i*channels+ch];
                buffer[offset+i] = (float)(sum/channels);
            }
            return frames;
        }
    }
}
