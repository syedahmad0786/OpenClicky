using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using OpenClicky.Core.Dictation;

namespace OpenClicky.Agent;

public sealed partial class DictationTarget
{
    // Positive native-control evidence, not a window-title heuristic. Other providers remain draft-only.
    public bool IsKnownSingleLine => NativeEditMultiline() is false;

    private bool? NativeEditMultiline()
    {
        try
        {
            var c = _element.Current;
            if (c.IsPassword || !c.IsEnabled || c.ControlType != ControlType.Edit || c.FrameworkId != "Win32") return null;
            var handle = new IntPtr(c.NativeWindowHandle);
            if (handle == IntPtr.Zero || handle != Focus) return null;
            var name = new StringBuilder(256);
            if (GetClassNameW(handle, name, name.Capacity) == 0 || !string.Equals(name.ToString(), "Edit", StringComparison.OrdinalIgnoreCase)) return null;
            GetWindowThreadProcessId(handle, out var processId);
            if (processId != c.ProcessId) return null;
            using var process = Process.GetProcessById(c.ProcessId);
            if (IsTerminalProcess(process.ProcessName)) return null;
            return (GetWindowLongW(handle, -16) & 0x0004) != 0; // ES_MULTILINE
        }
        catch (Exception) { return null; }
    }

    public MultilineSnapshot? CaptureSafeMultiline(IEnumerable<string>? exclusions = null)
    {
        try
        {
            if (!Revalidate(true, exclusions) || NativeEditMultiline() is not true) return null;
            var pattern = TryValuePattern(_element);
            if (pattern is null || pattern.Current.IsReadOnly) return null;
            var value = pattern.Current.Value;
            var start = 0;
            var length = 0;
            // Never guess a caret in nonempty text. Exact document/selection agreement is required.
            if (value.Length > 0)
            {
                if (!_element.TryGetCurrentPattern(TextPattern.Pattern, out var raw)) return null;
                var text = (TextPattern)raw;
                var selections = text.GetSelection();
                if (selections.Length != 1 || text.DocumentRange.GetText(-1) != value) return null;
                var head = text.DocumentRange.Clone();
                head.MoveEndpointByRange(TextPatternRangeEndpoint.End, selections[0], TextPatternRangeEndpoint.Start);
                start = head.GetText(-1).Length;
                var selected = selections[0].GetText(-1);
                length = selected.Length;
                if (start > value.Length - length || value.Substring(start, length) != selected) return null;
            }
            return new(string.Join("/", _runtimeId), value, start, length);
        }
        catch (Exception) { return null; }
    }

    public FieldInsertOutcome InsertSafeMultiline(string text, MultilineSnapshot expected,
        CancellationToken ct, IEnumerable<string>? exclusions = null) =>
        SafeMultilineInsertion.Insert(text, expected, () => CaptureSafeMultiline(exclusions),
            value => (TryValuePattern(_element) ?? throw new InvalidOperationException("Value pattern disappeared.")).SetValue(value), ct);

    internal static bool IsTerminalProcess(string name) =>
        new[] { "cmd", "powershell", "pwsh", "WindowsTerminal", "OpenConsole", "conhost", "wsl", "bash", "mintty" }
            .Contains(name, StringComparer.OrdinalIgnoreCase);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(IntPtr handle, StringBuilder name, int count);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr handle, out int processId);
    [DllImport("user32.dll")]
    private static extern int GetWindowLongW(IntPtr handle, int index);
}
