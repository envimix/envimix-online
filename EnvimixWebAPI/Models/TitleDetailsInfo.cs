namespace EnvimixWebAPI.Models;

public sealed record TitleSummaryInfo(string Id, string? DisplayName);

public sealed record TitleDetailsInfo(
    string Id,
    string? DisplayName,
    string? Version,
    DateTimeOffset? ReleasedAt,
    bool Downloadable,
    int MapCount,
    int RecordCount,
    int PlayerCount,
    int SessionCount,
    TitleCampaignSummaryInfo[] Campaigns);

/// <summary>
/// A campaign of a title. <paramref name="Name"/> is empty for the title's main (unnamed) campaign.
/// </summary>
public sealed record TitleCampaignSummaryInfo(
    string Name,
    string? DisplayName,
    int? Order,
    int MapCount,
    DateTimeOffset? ReleasedAt,
    bool IsUnreleased);

/// <summary>
/// A campaign of a title with its maps. <paramref name="Name"/> is empty for the title's main (unnamed) campaign.
/// </summary>
public sealed record TitleCampaignInfo(
    string TitleId,
    string? TitleDisplayName,
    string Name,
    string? DisplayName,
    DateTimeOffset? ReleasedAt,
    bool IsUnreleased,
    TitleMapInfo[] Maps);

/// <summary>
/// <paramref name="Name"/> is empty (or null) for the title's main campaign; an empty <paramref name="DisplayName"/> clears it.
/// </summary>
public sealed record SetCampaignDisplayNameRequest(string? Name, string? DisplayName);

public sealed record TitleMapInfo(
    string Uid,
    string Name,
    string Collection,
    int? Order,
    string? DefaultCar,
    int? UnlockMedalPoints,
    bool HasSecret = false,
    bool SecretReward = false);
