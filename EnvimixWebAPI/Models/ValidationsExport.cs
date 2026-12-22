using System.ComponentModel;

namespace EnvimixWebAPI.Models;

/// <summary>
/// Validators of every campaign map of a title, cached until a validation of the title changes.
/// Release visibility and the title's default car setting are applied per request, as they don't depend on validations.
/// </summary>
[ImmutableObject(true)]
public sealed record ValidationsExport(ValidationsExportMap[] Maps);

/// <param name="CampaignName">Empty for the title's main campaign and maps without a campaign.</param>
/// <param name="DefaultCarId">Null when the map's default car is unknown.</param>
/// <param name="Validators">Validator per car ID, formatted as "nickname (login)". The default car is validated by the map author when known.</param>
[ImmutableObject(true)]
public sealed record ValidationsExportMap(
    string Uid,
    string Name,
    string Collection,
    int? CampaignId,
    string CampaignName,
    DateTimeOffset? CampaignReleasedAt,
    string? DefaultCarId,
    IReadOnlyDictionary<string, string> Validators)
{
    public bool IsReleased(DateTimeOffset now)
        => CampaignName == "" || (CampaignReleasedAt != null && CampaignReleasedAt <= now);
}
