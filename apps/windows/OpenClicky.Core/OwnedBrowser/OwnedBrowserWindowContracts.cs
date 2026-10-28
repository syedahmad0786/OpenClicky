using System.Text;
using System.Text.Json;
namespace OpenClicky.Core.OwnedBrowser;

public sealed record OwnedBrowserCapabilities(bool Downloads = false, bool Permissions = false, bool AgentControl = false);
public sealed record OwnedBrowserWorkspaceState(string Id, string Name);
public sealed record OwnedBrowserTabState(string Id, string Title, string Url, bool IsLoading, bool CanGoBack, bool CanGoForward);
public sealed record OwnedBrowserState(IReadOnlyList<OwnedBrowserWorkspaceState> Workspaces, string? ActiveWorkspaceId, IReadOnlyList<OwnedBrowserTabState> Tabs, string? ActiveTabId, string Status, string? Error, OwnedBrowserCapabilities Capabilities);
public sealed record OwnedBrowserCommand(string RequestId, string Command, JsonElement Payload);
public static class OwnedBrowserWindowContracts
{
    public const string Entry = "https://openclicky-browser-ui.local/browser.html";
    public const string Host = "openclicky-browser-ui.local";
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public static OwnedBrowserCommand Parse(string source, string json, string nonce)
    {
        if (source != Entry || string.IsNullOrEmpty(nonce) || json.Length > 65536 || Encoding.UTF8.GetByteCount(json) > 65536) throw Invalid();
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
            var r = doc.RootElement;
            Shape(r, "version", "nonce", "requestId", "command", "payload");
            if (r.GetProperty("version").GetInt32() != 1 || r.GetProperty("nonce").GetString() != nonce) throw Invalid();
            var id = Text(r, "requestId", 64);
            if (id.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))) throw Invalid();
            var cmd = Text(r, "command", 32); var p = r.GetProperty("payload");
            switch (cmd)
            {
                case "ready": case "back": case "forward": case "reload": case "stop": Shape(p); break;
                case "createWorkspace": Shape(p, "name"); Text(p, "name", 80); break;
                case "selectWorkspace": Shape(p, "workspaceId"); OwnedBrowserPolicy.CanonicalWorkspaceId(Text(p, "workspaceId", 36)); break;
                case "selectTab": case "closeTab": Shape(p, "tabId"); if (!Guid.TryParse(Text(p, "tabId", 36), out var tab) || tab == Guid.Empty) throw Invalid(); break;
                case "navigate": Shape(p, "url"); OwnedBrowserPolicy.AdmitNavigation(Text(p, "url", 4096)); break;
                case "newTab":
                    if (p.ValueKind != JsonValueKind.Object) throw Invalid();
                    if (p.EnumerateObject().Any()) { Shape(p, "url"); var url = p.GetProperty("url").GetString(); OwnedBrowserPolicy.AdmitNavigation(string.IsNullOrEmpty(url) ? "about:blank" : url); } break;
                default: throw Invalid();
            }
            return new(id, cmd, p.Clone());
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException) { throw Invalid(); }
    }
    private static string Text(JsonElement e, string key, int max)
    {
        var s = e.GetProperty(key).GetString();
        if (string.IsNullOrWhiteSpace(s) || s.Length > max || s.Any(char.IsControl)) throw Invalid();
        return s;
    }
    private static void Shape(JsonElement e, params string[] keys)
    {
        if (e.ValueKind != JsonValueKind.Object) throw Invalid();
        var names = e.EnumerateObject().Select(p => p.Name).ToArray();
        if (names.Length != keys.Length || names.Distinct().Count() != names.Length || keys.Except(names).Any()) throw Invalid();
    }
    private static ArgumentException Invalid() => new("Invalid browser command.");
}
