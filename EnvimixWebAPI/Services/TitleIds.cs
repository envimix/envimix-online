namespace EnvimixWebAPI.Services;

public static class TitleIds
{
    public const string EnvimixTurbo = "Envimix_Turbo@bigbang1112";
    public const string NadeoEnvimix = "Nadeo_Envimix@bigbang1112";

    private static readonly string[] DefaultMainCampaignNames = [""];

    // Nadeo Envimix has one campaign per environment; Platform is not part of the main completion
    private static readonly string[] NadeoEnvimixMainCampaignNames = ["Canyon", "Stadium", "Valley", "Lagoon"];

    /// <summary>
    /// Names of the campaigns that count towards the title's main completion.
    /// </summary>
    public static string[] GetMainCampaignNames(string? titleId) => titleId switch
    {
        NadeoEnvimix => NadeoEnvimixMainCampaignNames,
        _ => DefaultMainCampaignNames,
    };

    /// <summary>
    /// Whether the title lets players drive the map's default car. Titles without it only have Envimix stats.
    /// </summary>
    public static bool HasDefaultCar(string? titleId) => titleId != NadeoEnvimix;

    public static bool IsMainCampaign(string? titleId, string? campaignName)
        => campaignName is not null && GetMainCampaignNames(titleId).Contains(campaignName);
}
