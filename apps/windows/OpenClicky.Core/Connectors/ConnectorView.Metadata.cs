using System.Text.Json.Serialization;
namespace OpenClicky.Core.Shell;
public sealed partial record ConnectorView
{
    [JsonPropertyOrder(6)] public long Revision { get; init; }
    [JsonPropertyOrder(7)] public string? CapabilityDescription { get; init; }
}
