using System.Text.Json.Serialization;

namespace EnvimixWebAPI.Models;

public sealed class Campaign
{
    [JsonPropertyName(nameof(Name))] public required string Name { get; set; }
    [JsonPropertyName(nameof(ReleasedAt))] public required string ReleasedAt { get; set; }
    /// <summary>Empty when the campaign has no display name (never null, so ManiaScript can parse it).</summary>
    [JsonPropertyName(nameof(DisplayName))] public string DisplayName { get; set; } = "";
}
