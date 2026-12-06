namespace EnvimixWebAPI.Services;

/// <summary>
/// Resolves the Discord webhook URLs per title pack. Titles without a configured webhook get <see langword="null"/>, meaning nothing should be posted.
/// </summary>
public static class DiscordWebhooks
{
    public static string? GetValidationWebhookUrl(this IConfiguration config, string? titleId) => titleId switch
    {
        TitleIds.EnvimixTurbo => NullIfEmpty(config["DiscordValidationWebhook"]),
        TitleIds.NadeoEnvimix => NullIfEmpty(config["DiscordNadeoEnvimixValidationWebhook"]),
        _ => null,
    };

    public static string? GetRecordWebhookUrl(this IConfiguration config, string? titleId) => titleId switch
    {
        TitleIds.EnvimixTurbo => NullIfEmpty(config["DiscordRecordWebhook"]),
        TitleIds.NadeoEnvimix => NullIfEmpty(config["DiscordNadeoEnvimixRecordWebhook"]),
        _ => null,
    };

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
