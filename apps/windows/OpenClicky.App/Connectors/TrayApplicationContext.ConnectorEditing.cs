using System.Globalization;
using System.Text.Json;
using OpenClicky.Core;
using OpenClicky.Core.Shell;
namespace OpenClicky.App;
internal sealed partial class TrayApplicationContext
{
    // Parent routes settings.action connector.edit here. Endpoint/command are write-only replacements, never echoed.
    private void EditConnector(string? arg)
    {
        try
        {
            if (arg is null || arg.Length > ConnectorRequest.MaxArg) throw new ArgumentException();
            using var document = JsonDocument.Parse(arg, new JsonDocumentOptions { MaxDepth = 2 });
            var root = document.RootElement;
            string? Text(string key) => root.TryGetProperty(key, out var value) && value.ValueKind != JsonValueKind.Null ? value.GetString() : null;
            var key = Text("key");
            var row = _connectors.List().SingleOrDefault(r => r.Key == key);
            if (row is null || Text("since") != row.CreatedAt.ToString("O", CultureInfo.InvariantCulture) || !root.TryGetProperty("revision", out var rev) || rev.GetInt64() != row.Revision)
                throw new InvalidOperationException();
            var discard = root.TryGetProperty("discardCredentials", out var d) && d.GetBoolean();
            _connectors.EditCustom(row, Text("name") ?? row.DisplayName, Text("label"), Text("endpoint"), Text("command"), Text("args"), discard);
            _connectorTokens.TryRemove(row.Key, out _);
            // Persist a configured state so a normal page push does not auto-test the changed binding.
            _connectorChecks[row.Key] = new ConnectorCheck(ConnectorStatus.Configured, null, "Saved. Test or sign in explicitly before use.");
            _shell?.AddToast("Connector saved. Credentials were kept only if its address and command were unchanged.");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        { _shell?.AddToast("Could not save. Reopen the connector, check its fields, and explicitly discard credentials before changing its address or command."); }
        finally { RequestShellPush(); }
    }
}
