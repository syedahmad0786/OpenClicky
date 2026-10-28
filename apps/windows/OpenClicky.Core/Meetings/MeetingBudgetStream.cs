using System.Text;
using System.Text.Json;

namespace OpenClicky.Core.Meetings;

internal sealed class MeetingBudgetStream(int maximum) : MemoryStream
{
    private void Check(int count)
    {
        if (Length + count > maximum) throw new ArgumentException("Serialized meeting budget exceeded.");
    }
    public override void Write(byte[] buffer, int offset, int count) { Check(count); base.Write(buffer, offset, count); }
    public override void Write(ReadOnlySpan<byte> buffer) { Check(buffer.Length); base.Write(buffer); }
    public override void WriteByte(byte value) { Check(1); base.WriteByte(value); }
    internal static string Serialize<T>(T value, int maximum, bool indented = false)
    {
        using var stream = new MeetingBudgetStream(maximum);
        JsonSerializer.Serialize(stream, value, new JsonSerializerOptions { WriteIndented = indented });
        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, checked((int)stream.Length));
    }
}
