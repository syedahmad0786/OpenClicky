using OpenClicky.Core.Dictation;
namespace OpenClicky.App.Settings;

// No capture, provider or archive construction in this view. The host supplies the canonical service.
internal sealed class DictationToolsDialog : Form
{
    public DictationToolsDialog(DictationTranscriptArchive archive, Action<string?, IEnumerable<string>> setVocabulary, bool vocabularyReady)
    {
        Text = "Dictation tools"; Width = 700; Height = 700; MinimumSize = new Size(600, 600);
        StartPosition = FormStartPosition.CenterScreen; AppTheme.Apply(this);
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(16) };
        Controls.Add(flow);
        flow.Controls.Add(AppTheme.Label("Local dictation history", 14, true));
        flow.Controls.Add(AppTheme.Label(DictationTranscriptArchive.RetentionExplanation + " Text is not encrypted. OS account and disk protections apply. Retention runs when this archive is opened or used, not while the app is closed."));
        var enabled = new CheckBox { Text = "Save final dictated text for up to 14 days", AutoSize = true };
        var status = AppTheme.Label("");
        var history = new ListBox { Width = 620, Height = 110, AccessibleName = "Saved dictation entries" };
        var preview = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Width = 620, Height = 125, MaxLength = 12000, AccessibleName = "Editable transcript preview" };
        var actions = new FlowLayoutPanel { AutoSize = true };
        var refresh = AppTheme.Button("Refresh history"); var clear = AppTheme.Button("Clear history"); var copy = AppTheme.Button("Copy preview");
        actions.Controls.AddRange([refresh, clear, copy]);
        flow.Controls.AddRange([enabled, history, preview, actions, status]);
        bool loading = false;
        void Run(Action action) { try { action(); status.Text = ""; } catch (Exception ex) when (ex is not OutOfMemoryException) { status.Text = "Could not update local history. No save or deletion is confirmed. Try again."; } }
        void Reload()
        {
            loading = true;
            try { enabled.Checked = archive.BeginSession() is not null; history.Items.Clear(); preview.Clear(); foreach (var entry in archive.Read()) history.Items.Add(new HistoryItem(entry)); }
            finally { loading = false; }
        }
        enabled.CheckedChanged += (_, _) => { if (!loading) Run(() => { archive.SetEnabled(enabled.Checked); Reload(); }); };
        refresh.Click += (_, _) => Run(Reload);
        clear.Click += (_, _) => Run(() => { archive.Clear(); Reload(); });
        history.SelectedIndexChanged += (_, _) => preview.Text = (history.SelectedItem as HistoryItem)?.Entry.Text ?? "";
        copy.Click += (_, _) => { if (preview.Text.Length > 0) Run(() => Clipboard.SetText(preview.Text)); };
        flow.Controls.Add(AppTheme.Label("Next dictation only", 14, true));
        flow.Controls.Add(AppTheme.Label("Optional name and key terms you type here. Used once by local dictation, not saved to your dictionary. No documents or instructions."));
        flow.Controls.Add(AppTheme.Label("Name (optional)"));
        var name = new TextBox { Width = 620, MaxLength = 80, AccessibleName = "Next-session name" }; flow.Controls.Add(name);
        flow.Controls.Add(AppTheme.Label("Key terms (one per line)"));
        var terms = new TextBox { Width = 620, Height = 65, Multiline = true, MaxLength = 2000, AccessibleName = "Next-session key terms" }; flow.Controls.Add(terms);
        var apply = AppTheme.Button("Use for next dictation", true); apply.Enabled = vocabularyReady;
        apply.Click += (_, _) => { setVocabulary(name.Text, terms.Lines); status.Text = "Vocabulary queued for the next dictation only."; name.Clear(); terms.Clear(); };
        flow.Controls.Add(apply);
        if (!vocabularyReady) flow.Controls.Add(AppTheme.Label("Next-session vocabulary is unavailable until the native decoder integration is ready."));
        var close = AppTheme.Button("Close"); close.Click += (_, _) => Close(); flow.Controls.Add(close); CancelButton = close;
        Run(Reload); ResumeLayout();
    }
    private sealed record HistoryItem(DictationArchiveEntry Entry)
    {
        public override string ToString() => Entry.CreatedAt.ToLocalTime().ToString("g");
    }
}
