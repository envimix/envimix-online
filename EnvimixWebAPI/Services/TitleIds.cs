namespace EnvimixWebAPI.Services;

public static class TitleIds
{
    public const string EnvimixTurbo = "Envimix_Turbo@bigbang1112";
    public const string NadeoEnvimix = "Nadeo_Envimix@bigbang1112";
    public const string EnvimixNations = "Envimix_Nations@bigbang1112";

    /// <summary>
    /// Envimix Turbo campaign played on the World of Opreax map, unlocked progressively by medal points.
    /// </summary>
    public const string OpreaxCampaignName = "Opreax";

    private static readonly string[] DefaultMainCampaignNames = [""];

    // Nadeo Envimix has one campaign per environment; Platform is not part of the main completion
    private static readonly string[] NadeoEnvimixMainCampaignNames = ["Canyon", "Stadium", "Valley", "Lagoon"];

    // Envimix Nations has no unnamed campaign. Its Stadium campaign is shared from Nadeo Envimix, so it follows the rule there
    private static readonly string[] EnvimixNationsMainCampaignNames = ["TMNF", "TMN", "TMUF", "StarTrack", "ChaseAttack", "Chase"];

    /// <summary>
    /// Names of the campaigns that count towards the title's main completion.
    /// </summary>
    public static string[] GetMainCampaignNames(string? titleId) => titleId switch
    {
        NadeoEnvimix => NadeoEnvimixMainCampaignNames,
        EnvimixNations => EnvimixNationsMainCampaignNames,
        _ => DefaultMainCampaignNames,
    };

    public static bool IsMainCampaign(string? titleId, string? campaignName)
        => campaignName is not null && GetMainCampaignNames(titleId).Contains(campaignName);

    // TrafficCar was added to Nadeo Envimix after the title's release
    private static readonly DateTimeOffset NadeoEnvimixTrafficCarReleasedAt = new(2026, 12, 11, 17, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Cars that are temporarily left out of the title's stats (completion, skillpoints, activity points...), typically until their release.
    /// </summary>
    public static string[] GetStatsExcludedCars(string? titleId) => titleId switch
    {
        NadeoEnvimix when DateTimeOffset.UtcNow < NadeoEnvimixTrafficCarReleasedAt => ["TrafficCar"],
        _ => [],
    };

    public static bool IsCarExcludedFromStats(string? titleId, string? carId)
        => carId is not null && GetStatsExcludedCars(titleId).Contains(carId);

    /// <summary>
    /// Release date used for point calculation of a car in a title. Cars added later than the title/campaign use their own release date,
    /// otherwise <paramref name="campaignRelease"/> (campaign release, falling back to title release) is returned.
    /// </summary>
    public static DateTimeOffset? GetPointsReleaseDate(string? titleId, string? carId, DateTimeOffset? campaignRelease)
    {
        DateTimeOffset? carRelease = (titleId, carId) switch
        {
            (NadeoEnvimix, "TrafficCar") => NadeoEnvimixTrafficCarReleasedAt,
            _ => null,
        };

        if (carRelease is null)
        {
            return campaignRelease;
        }

        // a car cannot be driven before its campaign is released either
        return campaignRelease > carRelease ? campaignRelease : carRelease;
    }
}
