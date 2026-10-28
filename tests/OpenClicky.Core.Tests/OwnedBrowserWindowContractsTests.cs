using System.Text.Json;
using OpenClicky.Core.OwnedBrowser;
using Xunit;
namespace OpenClicky.Core.Tests;
public class OwnedBrowserWindowContractsTests
{
    private static string Message(string command, object payload, string nonce = "secret") => JsonSerializer.Serialize(new { version = 1, nonce, requestId = "r_1", command, payload });
    [Fact] public void ReadyIsAccepted() => Assert.Equal("ready", OwnedBrowserWindowContracts.Parse(OwnedBrowserWindowContracts.Entry, Message("ready", new {}), "secret").Command);
    [Theory] [InlineData("https://evil.test/")] [InlineData("https://openclicky-browser-ui.local/browser.html?x=1")] [InlineData("https://openclicky-browser-ui.local/other.html")]
    public void ExactSourceRequired(string source) => Assert.Throws<ArgumentException>(() => OwnedBrowserWindowContracts.Parse(source, Message("ready", new {}), "secret"));
    [Fact] public void NonceRequired() => Assert.Throws<ArgumentException>(() => OwnedBrowserWindowContracts.Parse(OwnedBrowserWindowContracts.Entry, Message("ready", new {}, "wrong"), "secret"));
    [Theory] [InlineData("eval")] [InlineData("deleteWorkspace")] [InlineData("agentControl")]
    public void UnknownCommandsDenied(string command) => Assert.Throws<ArgumentException>(() => OwnedBrowserWindowContracts.Parse(OwnedBrowserWindowContracts.Entry, Message(command, new {}), "secret"));
    [Fact] public void ExtraPayloadDenied() => Assert.Throws<ArgumentException>(() => OwnedBrowserWindowContracts.Parse(OwnedBrowserWindowContracts.Entry, Message("ready", new { url = "https://example.test" }), "secret"));
    [Theory] [InlineData("file:///C:/secret")] [InlineData("javascript:alert(1)")] [InlineData("mailto:x@y.test")]
    public void NavigationUsesCanonicalPolicy(string url) => Assert.Throws<ArgumentException>(() => OwnedBrowserWindowContracts.Parse(OwnedBrowserWindowContracts.Entry, Message("navigate", new { url }), "secret"));
    [Fact] public void OversizeDenied() => Assert.Throws<ArgumentException>(() => OwnedBrowserWindowContracts.Parse(OwnedBrowserWindowContracts.Entry, new string(' ', 65537), "secret"));
    [Fact] public void DuplicatePropertiesDenied() => Assert.Throws<ArgumentException>(() => OwnedBrowserWindowContracts.Parse(OwnedBrowserWindowContracts.Entry, "{\"version\":1,\"version\":1}", "secret"));
    [Fact] public void CapabilitiesFailClosed() { var c = new OwnedBrowserCapabilities(); Assert.False(c.Downloads || c.Permissions || c.AgentControl); }
}
