using OpenClicky.Core.Settings;
namespace OpenClicky.Core.Tests;
public sealed class ConnectorEditTests : IDisposable
{
    private readonly string db = Path.Combine(Path.GetTempPath(), "connector-edit-" + Guid.NewGuid() + ".db");
    private readonly Secrets secrets = new();
    private ConnectorRegistry Registry() => new(secrets, db);
    [Fact] public void EditPreservesKeyAndSecretsAndRejectsStaleSnapshot()
    {
        var r = Registry(); var row = r.Add("Old", "https://example.test/mcp", "Authorization", "Bearer private");
        var updated = r.EditCustom(row, "New", "Work");
        Assert.Equal(row.Key, updated.Key); Assert.Equal(row.CreatedAt, updated.CreatedAt);
        Assert.Equal("Bearer private", r.Secret(row.Key)!.HeaderValue);
        Assert.False(ConnectorRegistry.IsCurrent(r.List(), row)); Assert.Null(r.Secret(row)); Assert.NotNull(r.Secret(updated));
        Assert.Throws<InvalidOperationException>(() => r.EditCustom(row, "Stale", null));
        r.SaveSecret(row, new ConnectorSecret("https://wrong.test", null, null));
        Assert.Equal("Bearer private", r.Secret(row.Key)!.HeaderValue);
    }
    [Fact] public void RebindRequiresExplicitCredentialDiscardAndNeverReusesCredentials()
    {
        var r = Registry(); var row = r.Add("Old", "https://example.test/a", "Authorization", "Bearer private");
        Assert.Throws<InvalidOperationException>(() => r.EditCustom(row, "Old", null, "https://example.test/b"));
        var fresh = r.EditCustom(row, "Old", null, "https://example.test/b", discardCredentials: true);
        Assert.Null(r.Secret(row.Key)!.HeaderValue); Assert.Equal(ConnectorAuth.None, fresh.Auth);
        Assert.False(fresh.SignedIn); Assert.Equal("https://example.test/b", r.Secret(row.Key)!.Url);
    }
    [Fact] public void InvalidEndpointAndCatalogEditsAreRejected()
    {
        var r = Registry(); var row = r.Add("Old", "https://example.test/mcp", null, null);
        Assert.Throws<ArgumentException>(() => r.EditCustom(row, "Old", null, "http://example.test/mcp", discardCredentials: true));
        var catalog = r.Add(new NewConnector("App", ConnectorKind.Remote, "example.test", "linear", null, ConnectorAuth.None, new("https://example.test", null, null)));
        Assert.Throws<InvalidOperationException>(() => r.EditCustom(catalog, "New", null));
    }
    [Fact] public void LocalArgumentsUseExistingPolicy()
    {
        var r = Registry(); var row = r.Add(new NewConnector("Local", ConnectorKind.Local, "npx", null, null, ConnectorAuth.None, new("", null, null) { Command = "npx", Arguments = ["old"] }));
        Assert.Throws<ArgumentException>(() => r.EditCustom(row, "Local", null, command: "npx", arguments: new string('x', 1001), discardCredentials: true));
        var next = r.EditCustom(row, "Local", null, command: "node", arguments: "server.js\n--safe", discardCredentials: true);
        Assert.Equal("node", r.Secret(next.Key)!.Command); Assert.Equal(2, r.Secret(next.Key)!.Arguments!.Count);
    }
    [Fact] public void SummaryIsBoundedSingleLineFromNamesOnly()
    {
        var result = ConnectorCapabilities.Describe(["read_notes", "search_notes", "read_notes", "bad\nname", new string('x', 200)]);
        Assert.Equal("Tools: read_notes, search_notes", result);
        Assert.Null(ConnectorCapabilities.Describe([]));
        Assert.True(ConnectorCapabilities.Describe(Enumerable.Range(0, 100).Select(i => "tool_" + i))!.Length <= 180);
    }
    public void Dispose() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); foreach(var f in Directory.GetFiles(Path.GetDirectoryName(db)!, Path.GetFileName(db) + "*")) File.Delete(f); }
    private sealed class Secrets : ISecretStore { private readonly Dictionary<string,string> values = new(); public string? Get(string n)=>values.GetValueOrDefault(n); public void Set(string n,string v)=>values[n]=v; public void Delete(string n)=>values.Remove(n); }
}

