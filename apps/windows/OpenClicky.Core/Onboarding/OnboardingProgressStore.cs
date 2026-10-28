using System.Text.Json;
using OpenClicky.Core.Shell;
namespace OpenClicky.Core.Onboarding;

/// <summary>Position only, separate from settings, secrets and all consent receipts.</summary>
public sealed class OnboardingProgressStore(string path)
{
    private sealed record Checkpoint(int Version, OnboardingStep Step);
    public OnboardingStep? Load()
    {
        try
        {
            if (!File.Exists(path)) return null;
            var value = JsonSerializer.Deserialize<Checkpoint>(File.ReadAllText(path));
            return value is { Version: 1 } && Enum.IsDefined(value.Step) ? value.Step : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }
    public void Save(OnboardingStep step)
    {
        if (!Enum.IsDefined(step)) throw new ArgumentOutOfRangeException(nameof(step));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(new Checkpoint(1, step)));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
    public void Clear() => File.Delete(path);
}
