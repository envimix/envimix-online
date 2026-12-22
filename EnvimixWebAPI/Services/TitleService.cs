using EnvimixWebAPI.Entities;
using EnvimixWebAPI.Extensions;
using EnvimixWebAPI.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using ManiaAPI.ManiaPlanetAPI;
using System.Diagnostics;
using System.Security.Claims;

namespace EnvimixWebAPI.Services;

public interface ITitleService
{
    Task<TitleReleaseInfo?> GetTitleReleaseInfoAsync(string titleId, ClaimsPrincipal principal, CancellationToken cancellationToken);
    Task<DateTimeOffset?> GetTitleReleaseDateAsync(string titleId, CancellationToken cancellationToken);
    Task<Dictionary<string, DateTimeOffset>> GetCampaignReleaseDatesAsync(string titleId, CancellationToken cancellationToken);
    /// <summary>
    /// Whether any campaign map of the title has the default car enabled.
    /// </summary>
    Task<bool> HasDefaultCarAsync(string titleId, CancellationToken cancellationToken);

    /// <summary>
    /// Ids of the title's campaigns (shared ones included) that have the default car disabled.
    /// Contains 0 when that applies to the title's maps without a campaign, which belong to its main (unnamed) one.
    /// </summary>
    Task<HashSet<int>> GetCampaignsWithoutDefaultCarAsync(string titleId, CancellationToken cancellationToken);

    /// <summary>
    /// The title itself, followed by primary titles of the campaigns it shares.
    /// </summary>
    Task<string[]> GetCampaignTitleIdsAsync(string titleId, CancellationToken cancellationToken);

    Task<bool> SubmitTitleAsync(TitleSubmitRequest request, CancellationToken cancellationToken);
    Task<bool> RegisterTitleAsync(TitleRegistrationRequest request, CancellationToken cancellationToken);
}

public sealed class TitleService(AppDbContext db, HybridCache cache, ManiaPlanetIngameAPI mpIngameApi) : ITitleService
{
    private static readonly ActivitySource ActivitySource = new("EnvimixWebAPI.Services.TitleService");

    public async Task<TitleReleaseInfo?> GetTitleReleaseInfoAsync(string titleId, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var title = await db.Titles
            .Where(x => x.Id == titleId)
            .Select(x => new
            {
                x.Campaigns,
                x.ExtraCampaigns,
                x.ReleasedAt,
                x.Key
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (title is null)
        {
            return null;
        }

        var releasedAt = title.ReleasedAt;

        // for admins, allow access to title pack immediately
        /*if (releasedAt.HasValue && principal.IsInRole(Roles.Admin))
        {
            var adminReleaseDate = DateTimeOffset.UtcNow - TimeSpan.FromMinutes(5);
            releasedAt = releasedAt.Value > adminReleaseDate ? adminReleaseDate : releasedAt.Value;
        }*/

        // the title's own campaigns win over shared ones of the same name
        var campaignsReleasedAt = title.Campaigns
            .Concat(title.ExtraCampaigns)
            .Where(x => x.Name != "")
            .DistinctBy(x => x.Name)
            .ToDictionary(
                x => x.Name,
                x => x.ReleasedAt.HasValue ? x.ReleasedAt.Value.ToUnixTimeSeconds().ToString() : ""
            );

        return new TitleReleaseInfo
        {
            ReleasedAt = releasedAt.HasValue ? releasedAt.Value.ToUnixTimeSeconds().ToString() : "",
            Key = releasedAt.HasValue && DateTimeOffset.UtcNow >= (releasedAt.Value - TimeSpan.FromSeconds(2)) ? (title.Key ?? "") : "",
            CampaignsReleasedAt = campaignsReleasedAt
        };
    }

    public async Task<DateTimeOffset?> GetTitleReleaseDateAsync(string titleId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySource.StartActivity(nameof(GetTitleReleaseDateAsync));
        activity?.SetTag("titleId", titleId);

        return await cache.GetOrCreateAsync($"TitleReleaseDate_{titleId}", async token =>
        {
            return await db.Titles
                .Where(x => x.Id == titleId)
                .Select(x => x.ReleasedAt)
                .FirstOrDefaultAsync(token);
        }, new() { Expiration = TimeSpan.FromHours(1) }, cancellationToken: cancellationToken);
    }

    public async Task<Dictionary<string, DateTimeOffset>> GetCampaignReleaseDatesAsync(string titleId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySource.StartActivity(nameof(GetCampaignReleaseDatesAsync));
        activity?.SetTag("titleId", titleId);
        return await cache.GetOrCreateAsync($"CampaignReleaseDates_{titleId}", async token =>
        {
            return await db.Campaigns
                .Where(x => x.TitlePackId == titleId && x.Name != "" && x.ReleasedAt.HasValue)
                .ToDictionaryAsync(x => x.Name, x => x.ReleasedAt!.Value, token);
        }, new() { Expiration = TimeSpan.FromHours(1) }, cancellationToken: cancellationToken);
    }

    public async Task<bool> HasDefaultCarAsync(string titleId, CancellationToken cancellationToken)
    {
        return await cache.GetOrCreateAsync($"TitleHasDefaultCar_{titleId}", async token =>
        {
            // campaign maps without a campaign belong to the title's main (unnamed) campaign
            return await db.Maps
                .WhereCampaignMapOfTitle(titleId)
                .AnyAsync(x => !db.Campaigns.Any(c => !c.DefaultCarEnabled
                    && (c.Id == x.CampaignId || (x.CampaignId == null && c.TitlePackId == titleId && c.Name == ""))), token);
        }, new() { Expiration = TimeSpan.FromMinutes(5) }, cancellationToken: cancellationToken);
    }

    public async Task<HashSet<int>> GetCampaignsWithoutDefaultCarAsync(string titleId, CancellationToken cancellationToken)
    {
        return await cache.GetOrCreateAsync($"CampaignIdsWithoutDefaultCar_{titleId}", async token =>
        {
            var campaigns = await db.Campaigns
                .WhereCampaignOfTitle(titleId)
                .Where(x => !x.DefaultCarEnabled)
                .Select(x => new { x.Id, IsOwnMain = x.TitlePackId == titleId && x.Name == "" })
                .ToListAsync(token);

            var campaignIds = campaigns.Select(x => x.Id).ToHashSet();

            if (campaigns.Any(x => x.IsOwnMain))
            {
                campaignIds.Add(0);
            }

            return campaignIds;
        }, new() { Expiration = TimeSpan.FromMinutes(5) }, cancellationToken: cancellationToken);
    }

    public async Task<string[]> GetCampaignTitleIdsAsync(string titleId, CancellationToken cancellationToken)
    {
        return await cache.GetOrCreateAsync($"CampaignTitleIds_{titleId}", async token =>
        {
            var primaryTitleIds = await db.Campaigns
                .Where(x => x.TitlePackId != null && x.TitlePackId != titleId && x.ExtraTitles.Any(t => t.Id == titleId))
                .Select(x => x.TitlePackId!)
                .Distinct()
                .ToListAsync(token);

            return (string[])[titleId, .. primaryTitleIds];
        }, new() { Expiration = TimeSpan.FromMinutes(5) }, cancellationToken: cancellationToken);
    }

    public async Task<bool> SubmitTitleAsync(TitleSubmitRequest request, CancellationToken cancellationToken)
    {
        var title = await db.Titles.FirstOrDefaultAsync(t => t.Id == request.TitleId, cancellationToken);

        if (title is null)
        {
            title = new TitleEntity
            {
                Id = request.TitleId,
                ReleasedAt = DateTimeOffset.UtcNow
            };
            await db.Titles.AddAsync(title, cancellationToken);
        }

        title.DisplayName = request.Name;
        title.Version = request.Version;

        return await db.SaveChangesAsync(cancellationToken) > 0;
    }

    public async Task<bool> RegisterTitleAsync(TitleRegistrationRequest request, CancellationToken cancellationToken)
    {
        var titleInfo = await mpIngameApi.GetTitleByUidAsync(request.TitleId, cancellationToken);
        
        if (titleInfo is null)
        {
            return false;
        }
        
        var title = await db.Titles.FirstOrDefaultAsync(t => t.Id == titleInfo.Uid, cancellationToken);

        if (title is null)
        {
            title = new TitleEntity
            {
                Id = titleInfo.Uid,
                ReleasedAt =  null
            };
            await db.Titles.AddAsync(title, cancellationToken);
        }

        title.DisplayName = titleInfo.Name;

        return await db.SaveChangesAsync(cancellationToken) > 0;
    }
}
