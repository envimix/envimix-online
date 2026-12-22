namespace EnvimixWebAPI.Models;

/// <summary>
/// Number of maps of an environment in a campaign.
/// </summary>
public sealed record CampaignMapCount(string Campaign, string Environment, int Count);
