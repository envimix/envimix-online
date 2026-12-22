using EnvimixWebAPI.Entities;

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
}
