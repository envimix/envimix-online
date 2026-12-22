using System.ComponentModel.DataAnnotations;

namespace EnvimixWebAPI.Entities;

public sealed class TitleEntity
{
    [StringLength(64)]
    public required string Id { get; set; }

    [StringLength(255)]
    public string? DisplayName { get; set; }

    public required DateTimeOffset? ReleasedAt { get; set; }

    [StringLength(64)]
    public string? Key { get; set; }

    [StringLength(byte.MaxValue)]
    public string? Version { get; set; }

    public bool Downloadable { get; set; }

    public ICollection<CampaignEntity> Campaigns { get; set; } = [];

    /// <summary>
    /// Campaigns of other titles that this title includes too.
    /// </summary>
    public ICollection<CampaignEntity> ExtraCampaigns { get; set; } = [];
}
