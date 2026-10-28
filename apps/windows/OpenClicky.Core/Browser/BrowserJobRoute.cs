namespace OpenClicky.Core.Browser;
public sealed record BrowserJobRoute(string? WorkspaceId = null)
{
    public bool IsOwned => WorkspaceId is not null;
}
