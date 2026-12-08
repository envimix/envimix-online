namespace EnvimixWebsite;

public static class TitleUrls
{
    /// <summary>
    /// Display name of a title's main campaign, which has an empty name.
    /// </summary>
    public const string MainCampaignName = "Main campaign";

    public static string Get(string titleId)
        => $"/titles/{EscapeTitleId(titleId)}";

    /// <summary>
    /// Campaign page URL. Campaign names are only unique within a title, so campaigns live under it;
    /// the main (unnamed) campaign has its own route.
    /// </summary>
    public static string GetCampaign(string titleId, string? campaignName)
        => string.IsNullOrEmpty(campaignName)
            ? $"{Get(titleId)}/campaign"
            : $"{Get(titleId)}/campaigns/{Uri.EscapeDataString(campaignName)}";

    private static string EscapeTitleId(string titleId)
        => Uri.EscapeDataString(titleId).Replace("%40", "@", StringComparison.OrdinalIgnoreCase);
}
