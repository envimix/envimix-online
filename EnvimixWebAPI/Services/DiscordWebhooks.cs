namespace EnvimixWebAPI.Services;

/// <summary>
/// Resolves the Discord webhook URLs per title pack. Titles without a configured webhook get <see langword="null"/>, meaning nothing should be posted.
/// </summary>
public static class DiscordWebhooks
{
    public const string EnvimixTurboTitleId = "Envimix_Turbo@bigbang1112";
    public const string NadeoEnvimixTitleId = "Nadeo_Envimix@bigbang1112";

    public static string? GetValidationWebhookUrl(this IConfiguration config, string? titleId) => titleId switch
    {
        EnvimixTurboTitleId => NullIfEmpty(config["DiscordValidationWebhook"]),
        NadeoEnvimixTitleId => NullIfEmpty(config["DiscordNadeoEnvimixValidationWebhook"]),
        _ => null,
    };

    public static string? GetRecordWebhookUrl(this IConfiguration config, string? titleId) => titleId switch
    {
        EnvimixTurboTitleId => NullIfEmpty(config["DiscordRecordWebhook"]),
        NadeoEnvimixTitleId => NullIfEmpty(config["DiscordNadeoEnvimixRecordWebhook"]),
        _ => null,
    };

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
