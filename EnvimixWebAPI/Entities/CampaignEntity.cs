using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace EnvimixWebAPI.Entities;

[Index(nameof(Name))]
public sealed class CampaignEntity
{
    public int Id { get; set; }

    [StringLength(32)]
    public required string Name { get; set; }

    /// <summary>
    /// Name shown on the website instead of <see cref="Name"/>, set by admins. May contain formatting codes.
    /// </summary>
    [StringLength(255)]
    public string? DisplayName { get; set; }

    public TitleEntity? TitlePack { get; set; }
    public string? TitlePackId { get; set; }

    /// <summary>
    /// Position of the campaign within its title, from the order of the last campaign submission.
    /// </summary>
    public int? Order { get; set; }

    public DateTimeOffset? ReleasedAt { get; set; }

    /// <summary>
    /// Whether the campaign lets players drive the default car on its maps. Campaigns without it only have Envimix stats and leaderboards.
    /// Maps outside of campaigns always have the default car.
    /// </summary>
    public bool DefaultCarEnabled { get; set; } = true;
}
