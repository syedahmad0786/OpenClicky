namespace OpenClicky.Core;
/// <summary>Only actual MCP tool identifiers, never inferred permissions or provider identity.</summary>
public static class ConnectorCapabilities
{
    public static string? Describe(IEnumerable<string> names)
    {
        var valid = names.Take(1000).Where(n => !string.IsNullOrEmpty(n) && n.Length <= 48 && n.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.')).Distinct(StringComparer.Ordinal).Take(4).ToArray();
        if (valid.Length == 0) return null;
        var result = "Tools: " + string.Join(", ", valid);
        return result.Length <= 180 ? result : result[..177] + "...";
    }
}
