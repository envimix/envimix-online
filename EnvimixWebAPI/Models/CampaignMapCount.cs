namespace EnvimixWebAPI.Models;

/// <summary>
/// Number of maps of an environment in a campaign.
/// </summary>
public sealed record CampaignMapCount(int CampaignId, string Environment, int Count);
