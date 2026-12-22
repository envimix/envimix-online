using EnvimixWebAPI.Entities;
using EnvimixWebAPI.Services;
using Microsoft.EntityFrameworkCore;

namespace EnvimixWebAPI.Extensions;

public static class TitleMapExtensions
{
    /// <summary>
    /// Campaign maps of the title, including those of campaigns it shares with their primary title.
    /// </summary>
    public static IQueryable<MapEntity> WhereCampaignMapOfTitle(this IQueryable<MapEntity> maps, string titleId)
        => maps.Where(x => x.IsCampaignMap
            && (x.TitlePackId == titleId || x.Campaign!.ExtraTitles.Any(t => t.Id == titleId)));

    /// <summary>
    /// Campaigns of the title, including those it shares with their primary title.
    /// </summary>
    public static IQueryable<CampaignEntity> WhereCampaignOfTitle(this IQueryable<CampaignEntity> campaigns, string titleId)
        => campaigns.Where(x => x.TitlePackId == titleId || x.ExtraTitles.Any(t => t.Id == titleId));

    /// <summary>
    /// Whether the campaign counts towards the main completion of its titles. Shared campaigns follow the rule of their primary title,
    /// as their name only has a meaning there.
    /// </summary>
    public static bool IsMainCampaign(this CampaignEntity? campaign)
        => campaign is not null && TitleIds.IsMainCampaign(campaign.TitlePackId, campaign.Name);

    /// <summary>
    /// Ids of the title's campaigns (shared ones included) that count towards its main completion.
    /// </summary>
    public static async Task<List<int>> GetMainCampaignIdsAsync(this IQueryable<CampaignEntity> campaigns, string titleId, CancellationToken cancellationToken)
    {
        var titleCampaigns = await campaigns
            .WhereCampaignOfTitle(titleId)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return titleCampaigns
            .Where(x => x.IsMainCampaign())
            .Select(x => x.Id)
            .ToList();
    }
}
