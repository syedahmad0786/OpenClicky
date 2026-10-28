using OpenClicky.Core.Onboarding;
using OpenClicky.Core.Shell;
namespace OpenClicky.App;

/// <summary>A navigation view over the canonical flow, not another tour engine.</summary>
internal sealed class TourNavigationWindow : Form
{
    private readonly OnboardingFlow _flow;
    private readonly Func<bool> _canResume;
    private readonly Label _status;
    private readonly Button _back, _next, _skip, _resume, _restart;
    private readonly FlowLayoutPanel _steps;
    public TourNavigationWindow(OnboardingFlow flow, Func<bool> canResume, Action resume, Action restart,
        Action back, Action next, Action<OnboardingStep> jump, Action skip,
        Action? openOwnedBrowser, Action? openLocalMeetings)
    {
        _flow = flow;
        _canResume = canResume;
        Text = "OpenClicky tour navigation";
        AppTheme.Apply(this);
        ClientSize = new Size(680, 650);
        MinimumSize = new Size(680, 460);
        StartPosition = FormStartPosition.CenterScreen;
        var content = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true,
            FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(24) };
        Controls.Add(content);
        content.Controls.Add(AppTheme.Label("Explore at your own pace", 18, true));
        content.Controls.Add(AppTheme.Label("Navigation only changes the tour card. It does not run demos, approve access or reset your settings and credentials."));
        _status = AppTheme.Label("");
        content.Controls.Add(_status);
        _steps = new FlowLayoutPanel { Width = 610, Height = 180, AutoScroll = true };
        foreach (var step in OnboardingFlow.Steps)
        {
            var button = AppTheme.Button(step.ToString());
            button.Click += (_, _) => { jump(step); RefreshState(); };
            _steps.Controls.Add(button);
        }
        content.Controls.Add(_steps);
        var navigation = new FlowLayoutPanel { Width = 610, Height = 100 };
        Button Add(string label, Action action)
        {
            var button = AppTheme.Button(label);
            button.Click += (_, _) => { action(); RefreshState(); };
            navigation.Controls.Add(button);
            return button;
        }
        _back = Add("Back", back);
        _next = Add("Next", next);
        _skip = Add("Skip tour", skip);
        _resume = Add("Resume", resume);
        _restart = Add("Restart tour", restart);
        content.Controls.Add(navigation);
        content.Controls.Add(AppTheme.Label("Other workspaces", 13, true));
        content.Controls.Add(AppTheme.Label("OpenClicky browser is separate from the Chrome extension. Opening it does not connect an account or grant agent permission."));
        AddLink("Open OpenClicky browser", openOwnedBrowser);
        content.Controls.Add(AppTheme.Label("Recordings & meetings includes local sessions. Opening the library does not record. Source selection, participant acknowledgement and provider approval remain separate explicit steps. Local storage does not imply encryption; cloud processing needs separate approval."));
        AddLink("Open recordings & meetings", openLocalMeetings);
        void AddLink(string label, Action? callback)
        {
            var button = AppTheme.Button(label);
            button.Enabled = callback is not null;
            button.Click += (_, _) => callback?.Invoke();
            content.Controls.Add(button);
            if (callback is null) content.Controls.Add(AppTheme.Label("Not connected to this panel in this build."));
        }
        RefreshState();
        ResumeLayout(true);
    }
    public void RefreshState()
    {
        _status.Text = _flow.Active
            ? $"Step {_flow.View!.Index + 1} of {OnboardingFlow.Steps.Count}: {_flow.Step}" + (_flow.Busy ? " - Demo running; navigation waits." : "")
            : "Tour paused or finished. Resume a saved position, or restart from Welcome.";
        _back.Enabled = _flow.Active && !_flow.Busy && _flow.Step != OnboardingFlow.Steps[0];
        _next.Enabled = _flow.Active && !_flow.Busy && _flow.Step != OnboardingFlow.Steps[^1];
        _skip.Enabled = _flow.Active;
        _resume.Enabled = !_flow.Active && _canResume();
        _restart.Enabled = !_flow.Busy;
        foreach (Control control in _steps.Controls) control.Enabled = _flow.Active && !_flow.Busy;
    }
}
