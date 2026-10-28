using System.Globalization;
using System.Text.Json;
using OpenClicky.App.Settings;
using OpenClicky.Core;
namespace OpenClicky.App;
internal sealed partial class TrayApplicationContext
{
    private void ShowConnectorEditor(string? key)
    {
        var row = _connectors.List().SingleOrDefault(r => r.Key == key);
        if (row is null || (row.App is not null && row.App != "composio")) { _shell?.AddToast("Choose a custom connector to edit."); return; }
        Modal(() =>
        {
            using var owner = NativeSettings.TopMostOwner();
            using var form = new Form { Text = "Edit connector", FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(16) };
            AppTheme.Apply(form);
            var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
            TextBox Field(string caption, string value, int max) { flow.Controls.Add(AppTheme.Label(caption, 9, true)); var box = new TextBox { Text = value, Width = 420, MaxLength = max, AccessibleName = caption }; flow.Controls.Add(box); return box; }
            var name = Field("Display name (your label, not verified identity)", row.DisplayName, 60);
            var label = Field("Account / organization label (optional, supplied by you)", row.Label ?? "", 30);
            var explanation = AppTheme.Label("Leave replacement fields blank to keep saved configuration. Existing secrets are never displayed. Changing the address or command removes credentials; Save never connects.", 10); explanation.MaximumSize = new Size(420, 0); flow.Controls.Add(explanation);
            var binding = Field(row.Kind == ConnectorKind.Remote ? "Replacement HTTPS MCP address" : "Replacement command", "", 4000);
            TextBox? args = row.Kind == ConnectorKind.Local ? Field("Replacement arguments (one per line)", "", 8000) : null;
            if (args is not null) { args.Multiline = true; args.Height = 80; }
            var discard = new CheckBox { Text = "Remove existing credentials if address / command changes", AutoSize = true }; flow.Controls.Add(discard);
            var buttons = new FlowLayoutPanel { AutoSize = true };
            var save = AppTheme.Button("Save", true); save.DialogResult = DialogResult.OK;
            var cancel = AppTheme.Button("Cancel"); cancel.DialogResult = DialogResult.Cancel; buttons.Controls.AddRange([save, cancel]); flow.Controls.Add(buttons); form.Controls.Add(flow); form.AcceptButton = save; form.CancelButton = cancel;
            if (form.ShowDialog(owner) != DialogResult.OK) return false;
            EditConnector(JsonSerializer.Serialize(new { key = row.Key, since = row.CreatedAt.ToString("O", CultureInfo.InvariantCulture), revision = row.Revision, name = name.Text, label = label.Text, endpoint = row.Kind == ConnectorKind.Remote && binding.Text.Length > 0 ? binding.Text : null, command = row.Kind == ConnectorKind.Local && binding.Text.Length > 0 ? binding.Text : null, args = args is not null && args.Text.Length > 0 ? args.Text : null, discardCredentials = discard.Checked }));
            return true;
        }, false);
    }
}
