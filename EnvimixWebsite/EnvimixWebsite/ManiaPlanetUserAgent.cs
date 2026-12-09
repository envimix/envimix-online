using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace EnvimixWebsite;

/// <summary>
/// User agent sent by the ManiaPlanet game client (CNetHttpClient::InternalCreateRequest_Initiate), formatted as
/// <c>{GameNetworkName}/{GameVersion} ({Win64|Linux}; rv: {BuildDate}; context: {Context}; distro: {Distro})</c>,
/// for example <c>ManiaPlanet/3.3.0 (Win64; rv: 2019-11-19_18_50; context: none; distro: KOTOF)</c>.
/// </summary>
/// <param name="Game">Game network name, <c>ManiaPlanet</c>.</param>
/// <param name="Version">Game version, e.g. <c>3.3.0</c>.</param>
/// <param name="Platform"><c>Win64</c> or <c>Linux</c>.</param>
/// <param name="BuildDate">Build date (rv), e.g. <c>2019-11-19_18_50</c>.</param>
/// <param name="Context">Request context: <c>none</c>, <c>browser</c>, <c>menu</c>, <c>screen</c>, <c>ingame</c> or <c>updater</c>.</param>
/// <param name="Distro">Distribution, e.g. <c>KOTOF</c>.</param>
public sealed partial record ManiaPlanetUserAgent(
    string Game,
    string Version,
    string Platform,
    string? BuildDate,
    string? Context,
    string? Distro)
{
    public const string GameNetworkName = "ManiaPlanet";

    [GeneratedRegex(@"^(?<game>[^/\s]+)/(?<version>\S+)\s+\((?<details>[^)]*)\)\s*$")]
    private static partial Regex UserAgentRegex();

    public static bool TryParse(string? userAgent, [NotNullWhen(true)] out ManiaPlanetUserAgent? result)
    {
        result = null;

        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return false;
        }

        var match = UserAgentRegex().Match(userAgent.Trim());

        if (!match.Success)
        {
            return false;
        }

        var game = match.Groups["game"].Value;

        if (!string.Equals(game, GameNetworkName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var details = match.Groups["details"].Value.Split(';', StringSplitOptions.TrimEntries);
        var platform = details[0];
        string? buildDate = null;
        string? context = null;
        string? distro = null;

        foreach (var detail in details.AsSpan(1))
        {
            var separator = detail.IndexOf(':');

            if (separator == -1)
            {
                continue;
            }

            var key = detail[..separator].Trim();
            var value = detail[(separator + 1)..].Trim();

            switch (key)
            {
                case "rv":
                    buildDate = value;
                    break;
                case "context":
                    context = value;
                    break;
                case "distro":
                    distro = value;
                    break;
            }
        }

        result = new ManiaPlanetUserAgent(game, match.Groups["version"].Value, platform, buildDate, context, distro);
        return true;
    }

    public static bool TryParse(HttpRequest request, [NotNullWhen(true)] out ManiaPlanetUserAgent? result)
        => TryParse(request.Headers.UserAgent.ToString(), out result);
}
