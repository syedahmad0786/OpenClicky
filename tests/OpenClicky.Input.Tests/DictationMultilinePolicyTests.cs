using OpenClicky.Agent;
using Xunit;
namespace OpenClicky.Input.Tests;
public class DictationMultilinePolicyTests
{
    [Theory]
    [InlineData("cmd")]
    [InlineData("PWSH")]
    [InlineData("WindowsTerminal")]
    [InlineData("conhost")]
    public void TerminalProcessIsRejected(string name) => Assert.True(DictationTarget.IsTerminalProcess(name));
}
