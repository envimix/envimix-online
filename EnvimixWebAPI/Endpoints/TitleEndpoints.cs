using EnvimixWebAPI.Extensions;
using EnvimixWebAPI.Models;
using EnvimixWebAPI.Options;
using EnvimixWebAPI.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Security.Claims;
using System.Text;
using TmEssentials;

namespace EnvimixWebAPI.Endpoints;

public static class TitleEndpoints
{
    public static void Map(RouteGroupBuilder group)
    {
        group.WithTags("Title Pack");

        group.MapPost("", SubmitTitle).RequireAuthorization(Policies.AdminPolicy);
        group.MapPost("register", RegisterTitle);
        group.MapGet("", GetTitles).CacheOutput(x => x.Expire(TimeSpan.FromHours(1)).Tag("titles"));
        group.MapGet("{titleId}", GetTitle);
        group.MapGet("{titleId}/campaign", GetCampaign);
        group.MapGet("{titleId}/campaigns/{campaignName}", GetCampaign);
        group.MapGet("{titleId}/validations/csv", GetTitleValidationsCsv);
        group.MapGet("{titleId}/campaign/validations/csv", GetCampaignValidationsCsv);
        group.MapGet("{titleId}/campaigns/{campaignName}/validations/csv", GetCampaignValidationsCsv);
        group.MapPost("{titleId}/campaigns/display-name", SetCampaignDisplayName);
        group.MapGet("{titleId}/release", GetTitleRelease);
        group.MapGet("{titleId}/stats", GetTitleStats).CacheOutput(x => x.Expire(TimeSpan.FromMinutes(1)).Tag("title-stats"));
        group.MapGet("{titleId}/stats/general", GetGeneralStats).CacheOutput(x => x.Expire(TimeSpan.FromMinutes(1)).Tag("title-stats"));
        group.MapGet("{titleId}/stats/skillpoints", GetSkillpointStats).CacheOutput(x => x.Expire(TimeSpan.FromMinutes(1)).Tag("title-stats"));
        group.MapGet("{titleId}/stats/activity-points", GetActivityPointStats).CacheOutput(x => x.Expire(TimeSpan.FromMinutes(1)).Tag("title-stats"));
        group.MapGet("{titleId}/stats/completion", GetCompletionStats).CacheOutput(x => x.Expire(TimeSpan.FromMinutes(1)).Tag("title-stats"));
    }

    private static async Task<TitleSummaryInfo[]> GetTitles(
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        return await db.Titles
            .OrderBy(x => x.DisplayName ?? x.Id)
            .Select(x => new TitleSummaryInfo(x.Id, x.DisplayName))
            .ToArrayAsync(cancellationToken);
    }

    private static async Task<Results<Ok<TitleDetailsInfo>, NotFound>> GetTitle(
        string titleId,
        AppDbContext db,
        IEnvimaniaService envimaniaService,
        HybridCache cache,
        ClaimsPrincipal principal,
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        var title = await db.Titles
            .Where(x => x.Id == titleId)
            .Select(x => new
            {
                x.Id,
                x.DisplayName,
                x.Version,
                x.ReleasedAt,
                x.Downloadable
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (title is null)
        {
            return TypedResults.NotFound();
        }

        var now = DateTimeOffset.UtcNow;
        var mapsQuery = db.Maps.WhereCampaignMapOfTitle(titleId);

        if (!await envimaniaService.HasUnreleasedAccessAsync(principal, EnvimaniaEndpoints.GetBearerToken(request), cancellationToken))
        {
            mapsQuery = mapsQuery.WhereCampaignReleased(now);
        }

        var campaignMaps = await mapsQuery
            .Select(x => new
            {
                Campaign = x.Campaign == null ? "" : x.Campaign.Name,
                ReleasedAt = x.Campaign == null ? null : x.Campaign.ReleasedAt
            })
            .ToListAsync(cancellationToken);

        var campaignEntities = (await db.Campaigns
            .WhereCampaignOfTitle(titleId)
            // the title's own campaigns win over shared ones of the same name
            .OrderByDescending(x => x.TitlePackId == titleId)
            .Select(x => new { x.Name, x.DisplayName, x.Order })
            .ToListAsync(cancellationToken))
            .DistinctBy(x => x.Name)
            .ToDictionary(x => x.Name);

        // by campaign order (from the last submission); campaigns without one go last, main campaign first, then by name
        var campaigns = campaignMaps
            .GroupBy(x => x.Campaign)
            .Select(x =>
            {
                var releasedAt = x.Max(map => map.ReleasedAt);
                var entity = campaignEntities.GetValueOrDefault(x.Key);
                var displayName = string.IsNullOrEmpty(entity?.DisplayName) ? null : entity.DisplayName;
                return x.Key == ""
                    ? new TitleCampaignSummaryInfo("", displayName, entity?.Order, x.Count(), releasedAt ?? title.ReleasedAt, IsUnreleased: false)
                    : new TitleCampaignSummaryInfo(x.Key, displayName, entity?.Order, x.Count(), releasedAt, IsUnreleased: releasedAt is null || releasedAt > now);
            })
            .OrderBy(x => x.Order is null)
            .ThenBy(x => x.Order)
            .ThenBy(x => x.Name != "")
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        // counts don't depend on the caller and scan the whole title's records, so share them briefly (same lifetime as title stats)
        var counts = await cache.GetOrCreateAsync($"TitleCounts_{titleId}", async token =>
        {
            var recordCount = await db.Records.CountAsync(x => x.TitleId == titleId && !x.Removed, token);
            var playerCount = await db.Records
                .Where(x => x.TitleId == titleId && !x.Removed)
                .Select(x => x.UserId)
                .Distinct()
                .CountAsync(token);
            var sessionCount = await db.EnvimaniaSessions.CountAsync(x => x.TitleId == titleId, token);
            return new TitleCounts(recordCount, playerCount, sessionCount);
        }, new() { Expiration = TimeSpan.FromMinutes(1) }, cancellationToken: cancellationToken);

        return TypedResults.Ok(new TitleDetailsInfo(
            title.Id,
            title.DisplayName,
            title.Version,
            title.ReleasedAt,
            title.Downloadable,
            campaignMaps.Count,
            counts.RecordCount,
            counts.PlayerCount,
            counts.SessionCount,
            campaigns));
    }

    private sealed record TitleCounts(int RecordCount, int PlayerCount, int SessionCount);

    /// <summary>
    /// A campaign of a title with its maps. Without <paramref name="campaignName"/> (the <c>{titleId}/campaign</c> route),
    /// the title's main (unnamed) campaign is returned. Campaign names are only unique within a title.
    /// </summary>
    private static async Task<Results<Ok<TitleCampaignInfo>, NotFound>> GetCampaign(
        string titleId,
        string? campaignName,
        AppDbContext db,
        IEnvimaniaService envimaniaService,
        ClaimsPrincipal principal,
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        campaignName ??= "";

        var title = await db.Titles
            .Where(x => x.Id == titleId)
            .Select(x => new { x.Id, x.DisplayName, x.ReleasedAt })
            .FirstOrDefaultAsync(cancellationToken);

        if (title is null)
        {
            return TypedResults.NotFound();
        }

        var now = DateTimeOffset.UtcNow;
        var campaign = await db.Campaigns
            .WhereCampaignOfTitle(titleId)
            .Where(x => x.Name == campaignName)
            .OrderByDescending(x => x.TitlePackId == titleId)
            .FirstOrDefaultAsync(cancellationToken);

        if (campaignName != "")
        {
            if (campaign is null)
            {
                return TypedResults.NotFound();
            }

            if (!campaign.IsReleased(now)
                && !await envimaniaService.HasUnreleasedAccessAsync(principal, EnvimaniaEndpoints.GetBearerToken(request), cancellationToken))
            {
                return TypedResults.NotFound();
            }
        }

        var mapsQuery = db.Maps.WhereCampaignMapOfTitle(titleId);
        mapsQuery = campaignName == ""
            ? mapsQuery.Where(x => x.Campaign == null || x.Campaign.Name == "")
            : mapsQuery.Where(x => x.CampaignId == campaign!.Id);

        var maps = await mapsQuery
            .OrderBy(x => x.Order == null)
            .ThenBy(x => x.Order)
            .ThenBy(x => x.Name)
            .Select(x => new TitleMapInfo(
                x.Id,
                x.Name,
                x.Collection,
                x.Order,
                x.DefaultCarId,
                x.UnlockMedalPoints,
                x.HasSecret,
                x.SecretReward))
            .ToArrayAsync(cancellationToken);

        if (maps.Length == 0)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(new TitleCampaignInfo(
            title.Id,
            title.DisplayName,
            campaign?.Name ?? "",
            string.IsNullOrEmpty(campaign?.DisplayName) ? null : campaign.DisplayName,
            campaignName == "" ? campaign?.ReleasedAt ?? title.ReleasedAt : campaign?.ReleasedAt,
            IsUnreleased: campaignName != "" && !campaign.IsReleased(now),
            maps));
    }

    /// <summary>
    /// Validators of the title's released campaign maps (unreleased ones too with unreleased access) as CSV:
    /// a row per map, a column per car, cells as "nickname (login)".
    /// </summary>
    private static async Task<Results<FileContentHttpResult, NotFound>> GetTitleValidationsCsv(
        string titleId,
        AppDbContext db,
        IEnvimaniaService envimaniaService,
        ITitleService titleService,
        IOptions<EnvimaniaOptions> envimaniaOptions,
        HybridCache cache,
        ClaimsPrincipal principal,
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        var export = await GetValidationsExportAsync(titleId, db, titleService, cache, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var hasUnreleasedAccess = export.Maps.All(x => x.IsReleased(now))
            || await envimaniaService.HasUnreleasedAccessAsync(principal, EnvimaniaEndpoints.GetBearerToken(request), cancellationToken);
        var maps = export.Maps.Where(x => hasUnreleasedAccess || x.IsReleased(now)).ToArray();

        if (maps.Length == 0)
        {
            return TypedResults.NotFound();
        }

        var campaignsWithoutDefaultCar = await titleService.GetCampaignsWithoutDefaultCarAsync(titleId, cancellationToken);
        return CreateValidationsCsvResult(maps, envimaniaOptions.Value.Car, campaignsWithoutDefaultCar, $"{titleId} validations");
    }

    /// <summary>
    /// Like <see cref="GetTitleValidationsCsv"/>, for one campaign. Without <paramref name="campaignName"/>, the title's main campaign.
    /// </summary>
    private static async Task<Results<FileContentHttpResult, NotFound>> GetCampaignValidationsCsv(
        string titleId,
        string? campaignName,
        AppDbContext db,
        IEnvimaniaService envimaniaService,
        ITitleService titleService,
        IOptions<EnvimaniaOptions> envimaniaOptions,
        HybridCache cache,
        ClaimsPrincipal principal,
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        campaignName ??= "";

        var export = await GetValidationsExportAsync(titleId, db, titleService, cache, cancellationToken);
        var maps = export.Maps.Where(x => x.CampaignName == campaignName).ToArray();

        if (maps.Length == 0)
        {
            return TypedResults.NotFound();
        }

        if (!maps[0].IsReleased(DateTimeOffset.UtcNow)
            && !await envimaniaService.HasUnreleasedAccessAsync(principal, EnvimaniaEndpoints.GetBearerToken(request), cancellationToken))
        {
            return TypedResults.NotFound();
        }

        var campaignsWithoutDefaultCar = await titleService.GetCampaignsWithoutDefaultCarAsync(titleId, cancellationToken);
        var fileName = campaignName == "" ? $"{titleId} validations" : $"{titleId} {campaignName} validations";
        return CreateValidationsCsvResult(maps, envimaniaOptions.Value.Car, campaignsWithoutDefaultCar, fileName);
    }

    private static async Task<ValidationsExport> GetValidationsExportAsync(
        string titleId,
        AppDbContext db,
        ITitleService titleService,
        HybridCache cache,
        CancellationToken cancellationToken)
    {
        // validations of shared maps clear the tags of their primary title
        var campaignTitleIds = await titleService.GetCampaignTitleIdsAsync(titleId, cancellationToken);

        return await cache.GetOrCreateAsync(CacheHelper.GetValidationsExportKey(titleId), async token =>
        {
            var maps = await db.Maps
                .WhereCampaignMapOfTitle(titleId)
                .Select(x => new
                {
                    x.Id,
                    x.Name,
                    x.Order,
                    x.Collection,
                    x.DefaultCarId,
                    x.AuthorLogin,
                    x.AuthorNickname,
                    x.CampaignId,
                    CampaignName = x.Campaign == null ? "" : x.Campaign.Name,
                    CampaignOrder = x.Campaign == null ? null : x.Campaign.Order,
                    CampaignReleasedAt = x.Campaign == null ? null : x.Campaign.ReleasedAt
                })
                .ToListAsync(token);

            // same validator as on the map page: the first finish with the map's lap count on normal gravity
            var validators = (await db.Records
                .Where(x => (x.Map.TitlePackId == titleId || x.Map.Campaign!.ExtraTitles.Any(t => t.Id == titleId))
                    && x.Map.IsCampaignMap
                    && x.Map.Laps > 0
                    && x.Laps == x.Map.Laps
                    && x.Gravity == 0
                    && !x.Removed)
                .GroupBy(x => new { x.MapId, x.CarId })
                .Select(g => g
                    .OrderBy(x => x.DrivenAt)
                    .ThenBy(x => x.Id)
                    .Select(x => new { x.MapId, x.CarId, Login = x.UserId, x.User.Nickname })
                    .First())
                .AsNoTracking()
                .ToListAsync(token))
                .ToLookup(x => x.MapId);

            // campaigns in title order (main campaign first among unordered ones), then maps in campaign order
            var exportMaps = maps
                .OrderBy(x => x.CampaignOrder is null)
                .ThenBy(x => x.CampaignOrder)
                .ThenBy(x => x.CampaignName != "")
                .ThenBy(x => x.CampaignName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Order is null)
                .ThenBy(x => x.Order)
                .ThenBy(x => x.Name)
                .Select(map =>
                {
                    var defaultCarId = Entities.MapEntity.GetDefaultCarId(map.DefaultCarId, map.Collection);
                    var mapValidators = validators[map.Id].ToDictionary(x => x.CarId, x => FormatValidator(x.Nickname, x.Login));

                    // the author validates the default car
                    if (defaultCarId is not null && !string.IsNullOrWhiteSpace(map.AuthorLogin))
                    {
                        mapValidators[defaultCarId] = FormatValidator(map.AuthorNickname, map.AuthorLogin);
                    }

                    return new ValidationsExportMap(
                        map.Id,
                        string.IsNullOrWhiteSpace(map.Name) ? map.Id : TextFormatter.Deformat(map.Name),
                        map.Collection,
                        map.CampaignId,
                        map.CampaignName,
                        map.CampaignReleasedAt,
                        defaultCarId,
                        mapValidators);
                })
                .ToArray();

            return new ValidationsExport(exportMaps);
        }, new() { Expiration = TimeSpan.FromDays(1) }, tags: campaignTitleIds.Select(CacheHelper.GetValidationsTag), cancellationToken: cancellationToken);
    }

    private static string FormatValidator(string? nickname, string login)
    {
        var name = string.IsNullOrWhiteSpace(nickname) ? "" : TextFormatter.Deformat(nickname).Trim();
        return name == "" ? login : $"{name} ({login})";
    }

    private static FileContentHttpResult CreateValidationsCsvResult(
        IReadOnlyCollection<ValidationsExportMap> maps,
        IEnumerable<string> configuredCars,
        IReadOnlySet<int> campaignsWithoutDefaultCar,
        string fileName)
    {
        // every configured car gets a column, so missing validations show up as empty cells
        var cars = configuredCars
            .Concat(maps.SelectMany(x => x.Validators.Keys))
            .Distinct()
            .OrderBy(CarOrder.GetIndex)
            .ThenBy(x => x, StringComparer.Ordinal)
            .ToArray();

        var csv = new StringBuilder();
        AppendCsvRow(csv, ["Map", "Environment", .. cars]);

        foreach (var map in maps)
        {
            // campaigns with the default car disabled do not showcase its validation, same as on the map page
            var showDefaultCar = !campaignsWithoutDefaultCar.Contains(map.CampaignId ?? 0);
            AppendCsvRow(csv, [map.Name, map.Collection, .. cars.Select(car => showDefaultCar || car != map.DefaultCarId
                ? map.Validators.GetValueOrDefault(car) ?? ""
                : "")]);
        }

        // BOM so that spreadsheet apps read nicknames as UTF-8
        byte[] data = [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(csv.ToString())];
        return TypedResults.File(data, "text/csv; charset=utf-8", $"{ToFileName(fileName)}.csv");
    }

    private static void AppendCsvRow(StringBuilder csv, IEnumerable<string> values)
    {
        csv.AppendJoin(',', values.Select(EscapeCsvValue));
        csv.Append("\r\n");
    }

    private static string EscapeCsvValue(string value)
    {
        // nicknames are player-controlled, so keep spreadsheet apps from evaluating them as formulas
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        return value.AsSpan().IndexOfAny(",\"\r\n") >= 0
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
    }

    private static string ToFileName(string value)
        => string.Concat(value.Select(c => char.IsLetterOrDigit(c) || c is '@' or '-' or '.' ? c : '_'));

    /// <summary>
    /// Sets (or with an empty value clears) the display name of a title's campaign. Admins only.
    /// The main campaign (empty name) gets its campaign entity created if it has none yet.
    /// </summary>
    private static async Task<Results<Ok, NotFound, ForbidHttpResult, BadRequest<string>>> SetCampaignDisplayName(
        string titleId,
        SetCampaignDisplayNameRequest body,
        AppDbContext db,
        IEnvimaniaService envimaniaService,
        ClaimsPrincipal principal,
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (!await envimaniaService.HasAdminAccessAsync(principal, EnvimaniaEndpoints.GetBearerToken(request), cancellationToken))
        {
            return TypedResults.Forbid();
        }

        var displayName = string.IsNullOrWhiteSpace(body.DisplayName) ? null : body.DisplayName.Trim();

        if (displayName?.Length > 255)
        {
            return TypedResults.BadRequest("Display name can be at most 255 characters long.");
        }

        var campaignName = body.Name ?? "";
        var campaigns = await db.Campaigns
            .Where(x => x.TitlePackId == titleId && x.Name == campaignName)
            .ToListAsync(cancellationToken);

        if (campaigns.Count == 0)
        {
            if (campaignName != "" || !await db.Titles.AnyAsync(x => x.Id == titleId, cancellationToken))
            {
                return TypedResults.NotFound();
            }

            var mainCampaign = new Entities.CampaignEntity { Name = "", TitlePackId = titleId };
            await db.Campaigns.AddAsync(mainCampaign, cancellationToken);
            campaigns.Add(mainCampaign);
        }

        foreach (var campaign in campaigns)
        {
            campaign.DisplayName = displayName;
        }

        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok();
    }

    private static async Task<Ok> SubmitTitle(
        TitleSubmitRequest request,
        ITitleService titleService,
        CancellationToken cancellationToken)
    {
        await titleService.SubmitTitleAsync(request, cancellationToken);
        return TypedResults.Ok();
    }

    private static async Task<Results<Ok, ForbidHttpResult>> RegisterTitle(
        TitleRegistrationRequest request,
        ITitleService titleService,
        IEnvimaniaService envimaniaService,
        IOutputCacheStore outputCache,
        HttpRequest httpRequest,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var accessToken = httpRequest.Headers.Authorization.ToString();
        var identityAccessToken = accessToken.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? accessToken["Bearer ".Length..].Trim()
            : null;

        if (!await envimaniaService.HasAdminAccessAsync(principal, identityAccessToken, cancellationToken))
        {
            return TypedResults.Forbid();
        }

        if (await titleService.RegisterTitleAsync(request, cancellationToken))
        {
            await outputCache.EvictByTagAsync("titles", cancellationToken);
        }

        return TypedResults.Ok();
    }

    private static async Task<Results<Ok<TitleReleaseInfo>, NotFound>> GetTitleRelease(
        string titleId,
        ITitleService titleService,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var info = await titleService.GetTitleReleaseInfoAsync(titleId, principal, cancellationToken);

        return info is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(info);
    }

    private static async Task<Results<Ok<GeneralStats>, NotFound>> GetGeneralStats(
        string titleId,
        IRatingService ratingService,
        IStarService starService,
        IEnvimaniaService envimaniaService,
        IUserService userService,
        ILogger<TitleService> logger,
        CancellationToken cancellationToken)
    {
        var ratings = await ratingService.GetAveragesByTitleIdAsync(titleId, cancellationToken);
        var stars = await starService.GetStarLoginsByTitleIdAsync(titleId, cancellationToken);
        var validations = await envimaniaService.GetValidationsByTitleIdAsync(titleId, cancellationToken);
        var playerRecords = await envimaniaService.GetPlayerRecordsByTitleIdAsync(titleId, cancellationToken);

        var mapCombinations = new Dictionary<string, Dictionary<string, CombinationStat>>();

        foreach (var validation in validations)
        {
            if (TitleIds.IsCarExcludedFromStats(titleId, validation.CarId))
            {
                continue;
            }

            var timeLoginPairs = playerRecords[$"{validation.MapId}_{validation.CarId}_{validation.Gravity}_{validation.Laps}"]
                .OrderBy(x => x.Time) // TODO: somehow put OrderBy as part of original query
                .ToArray();

            var skillpoints = timeLoginPairs
                .GroupBy(x => x.Time)
                .SelectMany(g => new[] { g.Key, g.Count() })
                .ToArray();

            var rating = ratings.GetValueOrDefault(validation.MapId)?
                .GetValueOrDefault($"{validation.CarId}_{validation.Gravity}_Time");

            var isDefaultCar = validation.IsDefaultCar();

            if (!mapCombinations.TryGetValue(validation.MapId, out var combinations))
            {
                mapCombinations[validation.MapId] = combinations = [];
            }

            combinations[$"{validation.CarId}_{validation.Gravity}"] = new CombinationStat
            {
                ValidationLogin = isDefaultCar ? "" : validation.UserId,
                ValidationDrivenAt = isDefaultCar ? "" : validation.DrivenAt.ToUnixTimeSeconds().ToString(),
                Difficulty = rating?.Difficulty ?? -1,
                Quality = rating?.Quality ?? -1,
                Skillpoints = skillpoints
            };
        }

        return TypedResults.Ok(new GeneralStats
        {
            Players = await userService.GetTitleUserInfosAsync(cancellationToken),
            Combinations = mapCombinations,
            Stars = stars
        });
    }

    private static async Task<Results<Ok<CompletionStats>, NotFound>> GetCompletionStats(
        string titleId,
        IEnvimaniaService envimaniaService,
        ITitleService titleService,
        IUserService userService,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var validations = await envimaniaService.GetValidationsByTitleIdAsync(titleId, cancellationToken);
        var playerRecords = await envimaniaService.GetPlayerRecordsByTitleIdAsync(titleId, cancellationToken);
        var campaignsWithoutDefaultCar = await titleService.GetCampaignsWithoutDefaultCarAsync(titleId, cancellationToken);
        var totalCombinations = await envimaniaService.GetTotalCombinationsAsync(titleId, campaignsWithoutDefaultCar, cancellationToken);
        var medalsByMapUid = configuration.GetSection("Medals").Get<Dictionary<string, MedalInfo>>() ?? [];

        var calculationStartTimestamp = Stopwatch.GetTimestamp();

        // titles without the default car in any campaign only have Envimix stats, so skip the default car and global work entirely
        var hasDefaultCar = await titleService.HasDefaultCarAsync(titleId, cancellationToken);

        var playerEnvimixCompleted = new Dictionary<string, int>();
        var playerDefaultCarCompleted = new Dictionary<string, CompletionMedals>();
        var playerDefaultCarFinished = new Dictionary<string, int>();

        var envimixValidationCount = 0;
        var defaultCarValidationCount = 0;
        var envimixCarValidationCounts = new Dictionary<string, int>();
        var defaultCarValidationCounts = new Dictionary<string, int>();

        var defaultCarMedalsPossible = 0;
        var defaultCarMedalsEarned = 0;
        var defaultCarMedalsPossibleByCar = new Dictionary<string, int>();
        var defaultCarMedalsEarnedByCar = new Dictionary<string, int>();

        var mapCombinations = new Dictionary<string, Dictionary<string, CombinationStat>>();

        var combinationRecordCount = new Dictionary<string, CombinationRecordCount>();
        var playerEnvimixCombinationCompleted = new Dictionary<string, Dictionary<string, int>>();
        var playerDefaultCarCombinationCompleted = new Dictionary<string, Dictionary<string, int>>();
        var playerDefaultCarCombinationMedals = new Dictionary<string, Dictionary<string, CompletionMedals>>();

        foreach (var validation in validations)
        {
            if ((validation.IsDefaultCar() && campaignsWithoutDefaultCar.Contains(validation.Map.CampaignId ?? 0))
                || TitleIds.IsCarExcludedFromStats(titleId, validation.CarId))
            {
                continue;
            }

            var timeLoginPairs = playerRecords[$"{validation.MapId}_{validation.CarId}_{validation.Gravity}_{validation.Laps}"]
                .OrderBy(x => x.Time) // TODO: somehow put OrderBy as part of original query
                .ToArray();

            var isDefaultCar = validation.IsDefaultCar();
            var isMainCampaign = TitleIds.IsMainCampaign(titleId, validation.Map.Campaign?.Name);

            if (isMainCampaign)
            {
                if (isDefaultCar)
                {
                    defaultCarValidationCount++;
                    defaultCarValidationCounts[$"{validation.CarId}_{validation.Gravity}"] = defaultCarValidationCounts.GetValueOrDefault($"{validation.CarId}_{validation.Gravity}") + 1;
                }
                else
                {
                    envimixValidationCount++;
                    envimixCarValidationCounts[$"{validation.CarId}_{validation.Gravity}"] = envimixCarValidationCounts.GetValueOrDefault($"{validation.CarId}_{validation.Gravity}") + 1;
                }
            }

            var totalRecordCount = timeLoginPairs.Length;

            var combinationKey = $"{validation.CarId}_{validation.Gravity}";
            if (!combinationRecordCount.TryGetValue(combinationKey, out var recCount))
            {
                combinationRecordCount[combinationKey] = recCount = new CombinationRecordCount();
            }

            if (isDefaultCar)
            {
                recCount.DefaultCar += totalRecordCount;
            }
            else
            {
                recCount.Envimix += totalRecordCount;
            }
            if (hasDefaultCar)
            {
                recCount.Global += totalRecordCount;
            }

            if (!playerDefaultCarCombinationCompleted.TryGetValue(combinationKey, out var combCompleted))
            {
                playerDefaultCarCombinationCompleted[combinationKey] = combCompleted = [];
            }
            if (!playerDefaultCarCombinationMedals.TryGetValue(combinationKey, out var combMedals))
            {
                playerDefaultCarCombinationMedals[combinationKey] = combMedals = [];
            }
            if (!playerEnvimixCombinationCompleted.TryGetValue(combinationKey, out var ecombCompleted))
            {
                playerEnvimixCombinationCompleted[combinationKey] = ecombCompleted = [];
            }

            var worstRanks = timeLoginPairs
                .Select((x, idx) => new { x.Time, Rank = idx + 1 })
                .GroupBy(x => x.Time)
                .ToDictionary(
                    g => g.Key,
                    g => g.Max(x => x.Rank)
                );

            var medalInfo = medalsByMapUid.GetValueOrDefault(validation.Map.Id);
            var duck = medalInfo?.Duck;
            var stm = medalInfo?.STM;
            var authorTime = validation.Map.AuthorTime;
            var goldTime = validation.Map.GoldTime;
            var silverTime = validation.Map.SilverTime;
            var bronzeTime = validation.Map.BronzeTime;
            var superGold = stm.HasValue && authorTime > 0 ? stm.Value - (int)Math.Floor((stm.Value - authorTime) * 0.125) : (int?)null;
            var superSilver = stm.HasValue && authorTime > 0 ? stm.Value - (int)Math.Floor((stm.Value - authorTime) * 0.25) : (int?)null;
            var superBronze = stm.HasValue && authorTime > 0 ? stm.Value - (int)Math.Floor((stm.Value - authorTime) * 0.5) : (int?)null;

            if (isDefaultCar && isMainCampaign && timeLoginPairs.Length > 0)
            {
                var bestTime = timeLoginPairs[0].Time;

                var possible = 0;
                var earned = 0;

                if (duck.HasValue) possible++;
                if (stm.HasValue) possible++;
                if (superGold.HasValue) possible++;
                if (superSilver.HasValue) possible++;
                if (superBronze.HasValue) possible++;
                if (authorTime > 0) possible++;
                if (goldTime > 0) possible++;
                if (silverTime > 0) possible++;
                if (bronzeTime > 0) possible++;

                if (bestTime <= duck) earned++;
                if (bestTime <= stm) earned++;
                if (bestTime <= superGold) earned++;
                if (bestTime <= superSilver) earned++;
                if (bestTime <= superBronze) earned++;
                if (authorTime > 0 && bestTime <= authorTime) earned++;
                if (goldTime > 0 && bestTime <= goldTime) earned++;
                if (silverTime > 0 && bestTime <= silverTime) earned++;
                if (bronzeTime > 0 && bestTime <= bronzeTime) earned++;

                defaultCarMedalsPossible += possible;
                defaultCarMedalsEarned += earned;

                defaultCarMedalsPossibleByCar[combinationKey] = defaultCarMedalsPossibleByCar.GetValueOrDefault(combinationKey) + possible;
                defaultCarMedalsEarnedByCar[combinationKey] = defaultCarMedalsEarnedByCar.GetValueOrDefault(combinationKey) + earned;
            }

            foreach (var (time, login) in timeLoginPairs)
            {
                if (isDefaultCar)
                {
                    if (isMainCampaign)
                    {
                        if (!playerDefaultCarCompleted.TryGetValue(login, out CompletionMedals? medals))
                        {
                            medals = new CompletionMedals();
                            playerDefaultCarCompleted[login] = medals;
                        }
                        if (!combMedals.TryGetValue(login, out var loginCombMedals))
                        {
                            combMedals[login] = loginCombMedals = new CompletionMedals();
                        }

                        if (time <= duck)
                        {
                            medals.Ducks += 1;
                            loginCombMedals.Ducks += 1;
                        }
                        if (time <= stm)
                        {
                            medals.STMs += 1;
                            loginCombMedals.STMs += 1;
                        }
                        if (time <= superGold)
                        {
                            medals.SuperGolds += 1;
                            loginCombMedals.SuperGolds += 1;
                        }
                        if (time <= superSilver)
                        {
                            medals.SuperSilvers += 1;
                            loginCombMedals.SuperSilvers += 1;
                        }
                        if (time <= superBronze)
                        {
                            medals.SuperBronzes += 1;
                            loginCombMedals.SuperBronzes += 1;
                        }
                        if (time <= authorTime)
                        {
                            medals.AuthorMedals += 1;
                            loginCombMedals.AuthorMedals += 1;
                        }
                        if (time <= goldTime)
                        {
                            medals.GoldMedals += 1;
                            loginCombMedals.GoldMedals += 1;
                        }
                        if (time <= silverTime)
                        {
                            medals.SilverMedals += 1;
                            loginCombMedals.SilverMedals += 1;
                        }
                        if (time <= bronzeTime)
                        {
                            medals.BronzeMedals += 1;
                            loginCombMedals.BronzeMedals += 1;
                        }

                        if (!playerDefaultCarFinished.ContainsKey(login))
                        {
                            playerDefaultCarFinished[login] = 0;
                        }
                        playerDefaultCarFinished[login] += 1;

                        if (!combCompleted.ContainsKey(login))
                        {
                            combCompleted[login] = 0;
                        }
                        combCompleted[login] += 1;
                    }
                }
                else
                {
                    if (isMainCampaign)
                    {
                        if (!playerEnvimixCompleted.ContainsKey(login))
                        {
                            playerEnvimixCompleted[login] = 0;
                        }
                        playerEnvimixCompleted[login] += 1;

                        if (!ecombCompleted.ContainsKey(login))
                        {
                            ecombCompleted[login] = 0;
                        }
                        ecombCompleted[login] += 1;
                    }
                }
            }
        }

        // NEW RULE: unfinished combinations cannot be rated

        var envimixCompletion = playerEnvimixCompleted
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key)
            .Select(x => new PlayerCompletion
            {
                Login = x.Key,
                Score = totalCombinations.EnvimixCount == 0 ? 0 : (float)x.Value / totalCombinations.EnvimixCount
            })
            .ToList();

        var defaultCarCompletion = !hasDefaultCar ? [] : playerDefaultCarCompleted
            .OrderByDescending(x => x.Value.Total)
            .ThenBy(x => x.Key)
            .Select(x => new PlayerMedals
            {
                Login = x.Key,
                Ducks = x.Value.Ducks,
                STMs = x.Value.STMs,
                SuperGolds = x.Value.SuperGolds,
                SuperSilvers = x.Value.SuperSilvers,
                SuperBronzes = x.Value.SuperBronzes,
                AuthorMedals = x.Value.AuthorMedals,
                GoldMedals = x.Value.GoldMedals,
                SilverMedals = x.Value.SilverMedals,
                BronzeMedals = x.Value.BronzeMedals
            })
            .ToList();

        var globalCompletion = !hasDefaultCar ? [] : playerEnvimixCompleted
            .Concat(playerDefaultCarFinished)
            .GroupBy(x => x.Key)
            .Select(g => new PlayerCompletion
            {
                Login = g.Key,
                Score = totalCombinations.TotalCount == 0 ? 0 : (float)g.Sum(x => x.Value) / totalCombinations.TotalCount
            })
            .OrderByDescending(x => x.Score)
            .ToList();

        var envimixCompletionPercentages = envimixCarValidationCounts
            .ToDictionary(
                kvp => kvp.Key,
                kvp =>
                {
                    var count = totalCombinations.GetEnvimixCarCountForCombination(kvp.Key);
                    return count == 0 ? 0f : (float)kvp.Value / count;
                });

        var defaultCarCompletionPercentages = !hasDefaultCar ? [] : defaultCarMedalsPossibleByCar
            .ToDictionary(
                kvp => kvp.Key,
                kvp =>
                {
                    var possible = kvp.Value;
                    var earned = defaultCarMedalsEarnedByCar.GetValueOrDefault(kvp.Key);
                    return possible == 0 ? 0f : (float)earned / possible;
                });

        var globalCompletionPercentages = !hasDefaultCar ? [] : envimixCarValidationCounts
            .Keys.Union(defaultCarValidationCounts.Keys)
            .ToDictionary(
                carId => carId,
                carId =>
                {
                    var envimixCount = totalCombinations.GetEnvimixCarCountForCombination(carId);
                    var defaultCarCount = totalCombinations.GetDefaultCarCountForCombination(carId);
                    var totalCount = envimixCount + defaultCarCount;
                    var completed = envimixCarValidationCounts.GetValueOrDefault(carId) + defaultCarValidationCounts.GetValueOrDefault(carId);
                    return totalCount == 0 ? 0f : (float)completed / totalCount;
                });

        var envimixCombinationCompletion = playerEnvimixCombinationCompleted
            .ToDictionary(
                kvp => kvp.Key,
                kvp =>
                {
                    var count = totalCombinations.GetEnvimixCarCountForCombination(kvp.Key);
                    return kvp.Value
                        .OrderByDescending(x => x.Value)
                        .ThenBy(x => x.Key)
                        .Select(x => new PlayerCompletion
                        {
                            Login = x.Key,
                            Score = count == 0 ? 0 : (float)x.Value / count
                        })
                        .ToList();
                }
            );

        var defaultCarCombinationCompletion = !hasDefaultCar ? [] : playerDefaultCarCombinationMedals
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value
                    .OrderByDescending(x => x.Value.Total)
                    .ThenBy(x => x.Key)
                    .Select(x => new PlayerMedals
                    {
                        Login = x.Key,
                        Ducks = x.Value.Ducks,
                        STMs = x.Value.STMs,
                        SuperGolds = x.Value.SuperGolds,
                        SuperSilvers = x.Value.SuperSilvers,
                        SuperBronzes = x.Value.SuperBronzes,
                        AuthorMedals = x.Value.AuthorMedals,
                        GoldMedals = x.Value.GoldMedals,
                        SilverMedals = x.Value.SilverMedals,
                        BronzeMedals = x.Value.BronzeMedals
                    })
                    .ToList()
            );

        var globalCombinationCompletion = !hasDefaultCar ? [] : playerDefaultCarCombinationCompleted
            .Concat(playerEnvimixCombinationCompleted)
            .GroupBy(x => x.Key)
            .ToDictionary(
                g => g.Key,
                g => g.SelectMany(x => x.Value)
                    .GroupBy(x => x.Key)
                    .Select(gg => new PlayerCompletion
                    {
                        Login = gg.Key,
                        Score = totalCombinations.GetTotalCountForCombination(g.Key) == 0 ? 0 : (float)gg.Sum(x => x.Value) / totalCombinations.GetTotalCountForCombination(g.Key)
                    })
                    .OrderByDescending(x => x.Score)
                    .ToList()
            );

        return TypedResults.Ok(new CompletionStats
        {
            EnvimixCompletionPercentage = totalCombinations.EnvimixCount == 0 ? 0 : (float)envimixValidationCount / totalCombinations.EnvimixCount,
            DefaultCarCompletionPercentage = defaultCarMedalsPossible == 0 ? 0 : (float)defaultCarMedalsEarned / defaultCarMedalsPossible,
            GlobalCompletionPercentage = !hasDefaultCar || totalCombinations.TotalCount == 0 ? 0 : (float)(envimixValidationCount + defaultCarValidationCount) / totalCombinations.TotalCount,
            EnvimixCompletionPercentages = envimixCompletionPercentages,
            DefaultCarCompletionPercentages = defaultCarCompletionPercentages,
            GlobalCompletionPercentages = globalCompletionPercentages,
            EnvimixCompletion = envimixCompletion,
            DefaultCarCompletion = defaultCarCompletion,
            GlobalCompletion = globalCompletion,
            CombinationRecordCount = combinationRecordCount,
            EnvimixCombinationCompletion = envimixCombinationCompletion,
            DefaultCarCombinationCompletion = defaultCarCombinationCompletion,
            GlobalCombinationCompletion = globalCombinationCompletion
        });
    }

    /// <summary>
    /// Resolves the release date used for point calculation of a validation. Shared maps use the release of their primary title,
    /// so that they earn the same points in every title (a later release would give negative points to earlier validations).
    /// </summary>
    private static async Task<Func<Entities.RecordEntity, DateTimeOffset?>> CreatePointsReleaseDateResolverAsync(
        string titleId,
        ITitleService titleService,
        CancellationToken cancellationToken)
    {
        var releases = new Dictionary<string, (DateTimeOffset? Title, Dictionary<string, DateTimeOffset> Campaigns)>();

        foreach (var id in await titleService.GetCampaignTitleIdsAsync(titleId, cancellationToken))
        {
            releases[id] = (
                await titleService.GetTitleReleaseDateAsync(id, cancellationToken),
                await titleService.GetCampaignReleaseDatesAsync(id, cancellationToken));
        }

        return validation =>
        {
            var mapTitleId = validation.Map.TitlePackId is string id && releases.ContainsKey(id) ? id : titleId;
            var (titleRelease, campaignReleases) = releases[mapTitleId];

            var campaignRelease = validation.Map.Campaign?.Name is string campaignName && campaignReleases.TryGetValue(campaignName, out var release)
                ? release
                : titleRelease;

            return TitleIds.GetPointsReleaseDate(mapTitleId, validation.CarId, campaignRelease);
        };
    }

    // Adds the points of the player to the area (campaign name or map UID) they were earned in
    private static void AddAreaPoints(Dictionary<string, Dictionary<string, int>> areaPoints, string area, string login, int points)
    {
        if (!areaPoints.TryGetValue(area, out var playerPoints))
        {
            areaPoints[area] = playerPoints = [];
        }
        playerPoints[login] = playerPoints.GetValueOrDefault(login) + points;
    }

    // Ranks the players of each area by their points, highest first
    private static Dictionary<string, List<PlayerScore>> RankAreaPoints(Dictionary<string, Dictionary<string, int>> areaPoints)
    {
        return areaPoints
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value
                    .OrderByDescending(x => x.Value)
                    .ThenBy(x => x.Key)
                    .Select(x => new PlayerScore
                    {
                        Login = x.Key,
                        Score = x.Value
                    })
                    .ToList()
            );
    }

    private static async Task<Results<Ok<SkillpointStats>, NotFound>> GetSkillpointStats(
        string titleId,
        IEnvimaniaService envimaniaService,
        ITitleService titleService,
        IUserService userService,
        CancellationToken cancellationToken)
    {
        var validations = await envimaniaService.GetValidationsByTitleIdAsync(titleId, cancellationToken);
        var playerRecords = await envimaniaService.GetPlayerRecordsByTitleIdAsync(titleId, cancellationToken);

        var calculationStartTimestamp = Stopwatch.GetTimestamp();

        // titles without the default car in any campaign only have Envimix stats, so skip the default car and global work entirely
        var hasDefaultCar = await titleService.HasDefaultCarAsync(titleId, cancellationToken);
        var campaignsWithoutDefaultCar = await titleService.GetCampaignsWithoutDefaultCarAsync(titleId, cancellationToken);

        var playerEnvimixSkillpoints = new Dictionary<string, int>();
        var playerDefaultCarSkillpoints = new Dictionary<string, int>();

        var playerEnvimixCombinationSkillpoints = new Dictionary<string, Dictionary<string, int>>();
        var playerDefaultCarCombinationSkillpoints = new Dictionary<string, Dictionary<string, int>>();

        // all counted cars together (Envimix and the default car), keyed by campaign name or map UID
        var playerCampaignSkillpoints = new Dictionary<string, Dictionary<string, int>>();
        var playerMapSkillpoints = new Dictionary<string, Dictionary<string, int>>();

        foreach (var validation in validations)
        {
            if ((validation.IsDefaultCar() && campaignsWithoutDefaultCar.Contains(validation.Map.CampaignId ?? 0))
                || TitleIds.IsCarExcludedFromStats(titleId, validation.CarId))
            {
                continue;
            }

            var timeLoginPairs = playerRecords[$"{validation.MapId}_{validation.CarId}_{validation.Gravity}_{validation.Laps}"]
                .OrderBy(x => x.Time) // TODO: somehow put OrderBy as part of original query
                .ToArray();

            var isDefaultCar = validation.IsDefaultCar();
            var isMainCampaign = TitleIds.IsMainCampaign(titleId, validation.Map.Campaign?.Name);

            var totalRecordCount = timeLoginPairs.Length;

            var combinationKey = $"{validation.CarId}_{validation.Gravity}";

            if (!playerDefaultCarCombinationSkillpoints.TryGetValue(combinationKey, out var combSkillpoints))
            {
                playerDefaultCarCombinationSkillpoints[combinationKey] = combSkillpoints = [];
            }
            if (!playerEnvimixCombinationSkillpoints.TryGetValue(combinationKey, out var ecombSkillpoints))
            {
                playerEnvimixCombinationSkillpoints[combinationKey] = ecombSkillpoints = [];
            }

            var campaignName = validation.Map.Campaign?.Name ?? "";

            var worstRanks = timeLoginPairs
                .Select((x, idx) => new { x.Time, Rank = idx + 1 })
                .GroupBy(x => x.Time)
                .ToDictionary(
                    g => g.Key,
                    g => g.Max(x => x.Rank)
                );

            foreach (var (time, login) in timeLoginPairs)
            {
                var rank = worstRanks[time];

                var loginSkillpoints = (int)Math.Ceiling((totalRecordCount - rank) * 100f / rank);

                AddAreaPoints(playerCampaignSkillpoints, campaignName, login, loginSkillpoints);
                AddAreaPoints(playerMapSkillpoints, validation.MapId, login, loginSkillpoints);

                if (isDefaultCar)
                {
                    if (!playerDefaultCarSkillpoints.ContainsKey(login))
                    {
                        playerDefaultCarSkillpoints[login] = 0;
                    }
                    playerDefaultCarSkillpoints[login] += loginSkillpoints;

                    if (!combSkillpoints.ContainsKey(login))
                    {
                        combSkillpoints[login] = 0;
                    }
                    combSkillpoints[login] += loginSkillpoints;
                }
                else
                {
                    if (!playerEnvimixSkillpoints.ContainsKey(login))
                    {
                        playerEnvimixSkillpoints[login] = 0;
                    }
                    playerEnvimixSkillpoints[login] += loginSkillpoints;

                    if (!ecombSkillpoints.ContainsKey(login))
                    {
                        ecombSkillpoints[login] = 0;
                    }
                    ecombSkillpoints[login] += loginSkillpoints;
                }
            }
        }

        // NEW RULE: unfinished combinations cannot be rated

        var envimixMostSkillpoints = playerEnvimixSkillpoints
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key)
            .Select(x => new PlayerScore
            {
                Login = x.Key,
                Score = x.Value
            })
            .ToList();

        var defaultCarMostSkillpoints = !hasDefaultCar ? [] : playerDefaultCarSkillpoints
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key)
            .Select(x => new PlayerScore
            {
                Login = x.Key,
                Score = x.Value
            })
            .ToList();

        var globalMostSkillpoints = !hasDefaultCar ? [] : playerEnvimixSkillpoints
            .Concat(playerDefaultCarSkillpoints)
            .GroupBy(x => x.Key)
            .Select(g => new PlayerScore
            {
                Login = g.Key,
                Score = g.Sum(x => x.Value)
            })
            .OrderByDescending(x => x.Score)
            .ToList();

        var envimixCombinationMostSkillpoints = playerEnvimixCombinationSkillpoints
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value
                    .OrderByDescending(x => x.Value)
                    .ThenBy(x => x.Key)
                    .Select(x => new PlayerScore
                    {
                        Login = x.Key,
                        Score = x.Value
                    })
                    .ToList()
            );

        var defaultCarCombinationMostSkillpoints = !hasDefaultCar ? [] : playerDefaultCarCombinationSkillpoints
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value
                    .OrderByDescending(x => x.Value)
                    .ThenBy(x => x.Key)
                    .Select(x => new PlayerScore
                    {
                        Login = x.Key,
                        Score = x.Value
                    })
                    .ToList()
            );

        var globalCombinationMostSkillpoints = !hasDefaultCar ? [] : playerDefaultCarCombinationSkillpoints
            .Concat(playerEnvimixCombinationSkillpoints)
            .GroupBy(x => x.Key)
            .ToDictionary(
                g => g.Key,
                g => g.SelectMany(x => x.Value)
                    .GroupBy(x => x.Key)
                    .Select(gg => new PlayerScore
                    {
                        Login = gg.Key,
                        Score = gg.Sum(x => x.Value)
                    })
                    .OrderByDescending(x => x.Score)
                    .ToList()
            );

        var campaignMostSkillpoints = RankAreaPoints(playerCampaignSkillpoints);
        var mapMostSkillpoints = RankAreaPoints(playerMapSkillpoints);

        var calculationElapsed = Stopwatch.GetElapsedTime(calculationStartTimestamp);

        return TypedResults.Ok(new SkillpointStats
        {
            CampaignMostSkillpoints = campaignMostSkillpoints,
            MapMostSkillpoints = mapMostSkillpoints,
            EnvimixMostSkillpoints = envimixMostSkillpoints,
            DefaultCarMostSkillpoints = defaultCarMostSkillpoints,
            GlobalMostSkillpoints = globalMostSkillpoints,
            EnvimixCombinationMostSkillpoints = envimixCombinationMostSkillpoints,
            DefaultCarCombinationMostSkillpoints = defaultCarCombinationMostSkillpoints,
            GlobalCombinationMostSkillpoints = globalCombinationMostSkillpoints
        });
    }

    private static async Task<Results<Ok<ActivityPointStats>, NotFound>> GetActivityPointStats(
        string titleId,
        IEnvimaniaService envimaniaService,
        ITitleService titleService,
        IUserService userService,
        CancellationToken cancellationToken)
    {
        var validations = await envimaniaService.GetValidationsByTitleIdAsync(titleId, cancellationToken);
        var playerRecords = await envimaniaService.GetPlayerRecordsByTitleIdAsync(titleId, cancellationToken);
        var getPointsReleaseDate = await CreatePointsReleaseDateResolverAsync(titleId, titleService, cancellationToken);

        var calculationStartTimestamp = Stopwatch.GetTimestamp();

        // titles without the default car in any campaign only have Envimix stats, so skip the default car and global work entirely
        var hasDefaultCar = await titleService.HasDefaultCarAsync(titleId, cancellationToken);
        var campaignsWithoutDefaultCar = await titleService.GetCampaignsWithoutDefaultCarAsync(titleId, cancellationToken);

        var playerEnvimixActivityPoints = new Dictionary<string, int>();
        var playerDefaultCarActivityPoints = new Dictionary<string, int>();

        var combinationRecordCount = new Dictionary<string, CombinationRecordCount>();
        var playerEnvimixCombinationActivityPoints = new Dictionary<string, Dictionary<string, int>>();
        var playerDefaultCarCombinationActivityPoints = new Dictionary<string, Dictionary<string, int>>();

        // all counted cars together (Envimix and the default car), keyed by campaign name or map UID
        var playerCampaignActivityPoints = new Dictionary<string, Dictionary<string, int>>();
        var playerMapActivityPoints = new Dictionary<string, Dictionary<string, int>>();

        foreach (var validation in validations)
        {
            if ((validation.IsDefaultCar() && campaignsWithoutDefaultCar.Contains(validation.Map.CampaignId ?? 0))
                || TitleIds.IsCarExcludedFromStats(titleId, validation.CarId))
            {
                continue;
            }

            var timeLoginPairs = playerRecords[$"{validation.MapId}_{validation.CarId}_{validation.Gravity}_{validation.Laps}"]
                .OrderBy(x => x.Time) // TODO: somehow put OrderBy as part of original query
                .ToArray();

            var isDefaultCar = validation.IsDefaultCar();
            var isMainCampaign = TitleIds.IsMainCampaign(titleId, validation.Map.Campaign?.Name);

            var totalRecordCount = timeLoginPairs.Length;

            var combinationKey = $"{validation.CarId}_{validation.Gravity}";

            if (!playerDefaultCarCombinationActivityPoints.TryGetValue(combinationKey, out var combActivityPoints))
            {
                playerDefaultCarCombinationActivityPoints[combinationKey] = combActivityPoints = [];
            }
            if (!playerEnvimixCombinationActivityPoints.TryGetValue(combinationKey, out var ecombActivityPoints))
            {
                playerEnvimixCombinationActivityPoints[combinationKey] = ecombActivityPoints = [];
            }

            var campaignName = validation.Map.Campaign?.Name;

            var campaignRelease = getPointsReleaseDate(validation);

            foreach (var (time, login) in timeLoginPairs)
            {
                var wr = timeLoginPairs[0].Time;
                var wrPb = wr * 1f / time;
                var activityPoints = (int)Math.Round(1000 * Math.Exp(totalRecordCount * (wrPb - 1)));

                if (!isDefaultCar && validation.UserId == login && campaignRelease.HasValue)
                {
                    var validationTimestampInSeconds = validation.DrivenAt.ToUnixTimeSeconds();
                    var titlePackReleaseTimestampInSeconds = campaignRelease.Value.ToUnixTimeSeconds();
                    var validationAge = validationTimestampInSeconds - titlePackReleaseTimestampInSeconds;
                    var extraActivityPoints = (int)Math.Round(100 + validationAge / 86400f * 10);
                    activityPoints += extraActivityPoints;
                }

                AddAreaPoints(playerCampaignActivityPoints, campaignName ?? "", login, activityPoints);
                AddAreaPoints(playerMapActivityPoints, validation.MapId, login, activityPoints);

                if (isDefaultCar)
                {
                    if (!playerDefaultCarActivityPoints.ContainsKey(login))
                    {
                        playerDefaultCarActivityPoints[login] = 0;
                    }
                    playerDefaultCarActivityPoints[login] += activityPoints;

                    if (!combActivityPoints.ContainsKey(login))
                    {
                        combActivityPoints[login] = 0;
                    }
                    combActivityPoints[login] += activityPoints;
                }
                else
                {
                    if (!playerEnvimixActivityPoints.ContainsKey(login))
                    {
                        playerEnvimixActivityPoints[login] = 0;
                    }
                    playerEnvimixActivityPoints[login] += activityPoints;

                    if (!ecombActivityPoints.ContainsKey(login))
                    {
                        ecombActivityPoints[login] = 0;
                    }
                    ecombActivityPoints[login] += activityPoints;
                }
            }
        }

        // NEW RULE: unfinished combinations cannot be rated

        var envimixMostActivityPoints = playerEnvimixActivityPoints
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key)
            .Select(x => new PlayerScore
            {
                Login = x.Key,
                Score = x.Value
            })
            .ToList();

        var defaultCarMostActivityPoints = !hasDefaultCar ? [] : playerDefaultCarActivityPoints
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key)
            .Select(x => new PlayerScore
            {
                Login = x.Key,
                Score = x.Value
            })
            .ToList();

        var globalMostActivityPoints = !hasDefaultCar ? [] : playerEnvimixActivityPoints
            .Concat(playerDefaultCarActivityPoints)
            .GroupBy(x => x.Key)
            .Select(g => new PlayerScore
            {
                Login = g.Key,
                Score = g.Sum(x => x.Value)
            })
            .OrderByDescending(x => x.Score)
            .ToList();

        var envimixCombinationMostActivityPoints = playerEnvimixCombinationActivityPoints
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value
                    .OrderByDescending(x => x.Value)
                    .ThenBy(x => x.Key)
                    .Select(x => new PlayerScore
                    {
                        Login = x.Key,
                        Score = x.Value
                    })
                    .ToList()
            );

        var defaultCarCombinationMostActivityPoints = !hasDefaultCar ? [] : playerDefaultCarCombinationActivityPoints
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value
                    .OrderByDescending(x => x.Value)
                    .ThenBy(x => x.Key)
                    .Select(x => new PlayerScore
                    {
                        Login = x.Key,
                        Score = x.Value
                    })
                    .ToList()
            );

        var globalCombinationMostActivityPoints = !hasDefaultCar ? [] : playerDefaultCarCombinationActivityPoints
            .Concat(playerEnvimixCombinationActivityPoints)
            .GroupBy(x => x.Key)
            .ToDictionary(
                g => g.Key,
                g => g.SelectMany(x => x.Value)
                    .GroupBy(x => x.Key)
                    .Select(gg => new PlayerScore
                    {
                        Login = gg.Key,
                        Score = gg.Sum(x => x.Value)
                    })
                    .OrderByDescending(x => x.Score)
                    .ToList()
            );

        var campaignMostActivityPoints = RankAreaPoints(playerCampaignActivityPoints);
        var mapMostActivityPoints = RankAreaPoints(playerMapActivityPoints);

        var calculationElapsed = Stopwatch.GetElapsedTime(calculationStartTimestamp);

        return TypedResults.Ok(new ActivityPointStats
        {
            CampaignMostActivityPoints = campaignMostActivityPoints,
            MapMostActivityPoints = mapMostActivityPoints,
            EnvimixMostActivityPoints = envimixMostActivityPoints,
            DefaultCarMostActivityPoints = defaultCarMostActivityPoints,
            GlobalMostActivityPoints = globalMostActivityPoints,
            EnvimixCombinationMostActivityPoints = envimixCombinationMostActivityPoints,
            DefaultCarCombinationMostActivityPoints = defaultCarCombinationMostActivityPoints,
            GlobalCombinationMostActivityPoints = globalCombinationMostActivityPoints,
        });
    }

    private static async Task<Results<Ok<TitleStats>, NotFound>> GetTitleStats(
        string titleId,
        IRatingService ratingService,
        IStarService starService,
        IEnvimaniaService envimaniaService,
        ITitleService titleService,
        IUserService userService,
        HttpContext context,
        HybridCache cache,
        ILogger<TitleService> logger,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.ETag = $"\"{Guid.NewGuid():n}\"";

        var ratings = await ratingService.GetAveragesByTitleIdAsync(titleId, cancellationToken);
        var stars = await starService.GetStarsByTitleIdAsync(titleId, cancellationToken);
        var validations = await envimaniaService.GetValidationsByTitleIdAsync(titleId, cancellationToken);
        var playerRecords = await envimaniaService.GetPlayerRecordsByTitleIdAsync(titleId, cancellationToken);
        var campaignsWithoutDefaultCar = await titleService.GetCampaignsWithoutDefaultCarAsync(titleId, cancellationToken);
        var totalCombinations = await envimaniaService.GetTotalCombinationsAsync(titleId, campaignsWithoutDefaultCar, cancellationToken);
        var getPointsReleaseDate = await CreatePointsReleaseDateResolverAsync(titleId, titleService, cancellationToken);

        var calculationStartTimestamp = Stopwatch.GetTimestamp();

        // titles without the default car in any campaign only have Envimix stats, so skip the default car and global work entirely
        var hasDefaultCar = await titleService.HasDefaultCarAsync(titleId, cancellationToken);

        var playerEnvimixSkillpoints = new Dictionary<string, int>();
        var playerEnvimixActivityPoints = new Dictionary<string, int>();
        var playerEnvimixCompleted = new Dictionary<string, int>();
        var playerDefaultCarSkillpoints = new Dictionary<string, int>();
        var playerDefaultCarActivityPoints = new Dictionary<string, int>();
        var playerDefaultCarCompleted = new Dictionary<string, int>();

        var envimixValidationCount = 0;
        var defaultCarValidationCount = 0;
        var envimixCarValidationCounts = new Dictionary<string, int>();
        var defaultCarValidationCounts = new Dictionary<string, int>();

        var mapCombinations = new Dictionary<string, Dictionary<string, CombinationStat>>();

        var combinationRecordCount = new Dictionary<string, CombinationRecordCount>();
        var playerEnvimixCombinationSkillpoints = new Dictionary<string, Dictionary<string, int>>();
        var playerEnvimixCombinationActivityPoints = new Dictionary<string, Dictionary<string, int>>();
        var playerEnvimixCombinationCompleted = new Dictionary<string, Dictionary<string, int>>();
        var playerDefaultCarCombinationSkillpoints = new Dictionary<string, Dictionary<string, int>>();
        var playerDefaultCarCombinationActivityPoints = new Dictionary<string, Dictionary<string, int>>();
        var playerDefaultCarCombinationCompleted = new Dictionary<string, Dictionary<string, int>>();

        foreach (var validation in validations)
        {
            if ((validation.IsDefaultCar() && campaignsWithoutDefaultCar.Contains(validation.Map.CampaignId ?? 0))
                || TitleIds.IsCarExcludedFromStats(titleId, validation.CarId))
            {
                continue;
            }

            var timeLoginPairs = playerRecords[$"{validation.MapId}_{validation.CarId}_{validation.Gravity}_{validation.Laps}"]
                .OrderBy(x => x.Time) // TODO: somehow put OrderBy as part of original query
                .ToArray();

            var skillpoints = timeLoginPairs
                .GroupBy(x => x.Time)
                .SelectMany(g => new[] { g.Key, g.Count() })
                .ToArray();

            var rating = ratings.GetValueOrDefault(validation.MapId)?
                .GetValueOrDefault($"{validation.CarId}_{validation.Gravity}_Time");

            var isDefaultCar = validation.IsDefaultCar();
            var isMainCampaign = TitleIds.IsMainCampaign(titleId, validation.Map.Campaign?.Name);

            if (isMainCampaign)
            {
                if (isDefaultCar)
                {
                    defaultCarValidationCount++;
                    defaultCarValidationCounts[$"{validation.CarId}_{validation.Gravity}"] = defaultCarValidationCounts.GetValueOrDefault($"{validation.CarId}_{validation.Gravity}") + 1;
                }
                else
                {
                    envimixValidationCount++;
                    envimixCarValidationCounts[$"{validation.CarId}_{validation.Gravity}"] = envimixCarValidationCounts.GetValueOrDefault($"{validation.CarId}_{validation.Gravity}") + 1;
                }
            }

            if (!mapCombinations.TryGetValue(validation.MapId, out var combinations))
            {
                mapCombinations[validation.MapId] = combinations = [];
            }

            combinations[$"{validation.CarId}_{validation.Gravity}"] = new CombinationStat
            {
                ValidationLogin = isDefaultCar ? "" : validation.UserId,
                ValidationDrivenAt = isDefaultCar ? "" : validation.DrivenAt.ToUnixTimeSeconds().ToString(),
                Difficulty = rating?.Difficulty ?? -1,
                Quality = rating?.Quality ?? -1,
                Skillpoints = skillpoints
            };

            var totalRecordCount = timeLoginPairs.Length;

            var combinationKey = $"{validation.CarId}_{validation.Gravity}";
            if (!combinationRecordCount.TryGetValue(combinationKey, out var recCount))
            {
                combinationRecordCount[combinationKey] = recCount = new CombinationRecordCount();
            }

            if (isDefaultCar)
            {
                recCount.DefaultCar += totalRecordCount;
            }
            else
            {
                recCount.Envimix += totalRecordCount;
            }
            if (hasDefaultCar)
            {
                recCount.Global += totalRecordCount;
            }

            if (!playerDefaultCarCombinationSkillpoints.TryGetValue(combinationKey, out var combSkillpoints))
            {
                playerDefaultCarCombinationSkillpoints[combinationKey] = combSkillpoints = [];
            }
            if (!playerDefaultCarCombinationActivityPoints.TryGetValue(combinationKey, out var combActivityPoints))
            {
                playerDefaultCarCombinationActivityPoints[combinationKey] = combActivityPoints = [];
            }
            if (!playerDefaultCarCombinationCompleted.TryGetValue(combinationKey, out var combCompleted))
            {
                playerDefaultCarCombinationCompleted[combinationKey] = combCompleted = [];
            }
            if (!playerEnvimixCombinationSkillpoints.TryGetValue(combinationKey, out var ecombSkillpoints))
            {
                playerEnvimixCombinationSkillpoints[combinationKey] = ecombSkillpoints = [];
            }
            if (!playerEnvimixCombinationActivityPoints.TryGetValue(combinationKey, out var ecombActivityPoints))
            {
                playerEnvimixCombinationActivityPoints[combinationKey] = ecombActivityPoints = [];
            }
            if (!playerEnvimixCombinationCompleted.TryGetValue(combinationKey, out var ecombCompleted))
            {
                playerEnvimixCombinationCompleted[combinationKey] = ecombCompleted = [];
            }

            var worstRanks = timeLoginPairs
                .Select((x, idx) => new { x.Time, Rank = idx + 1 })
                .GroupBy(x => x.Time)
                .ToDictionary(
                    g => g.Key,
                    g => g.Max(x => x.Rank)
                );

            var campaignName = validation.Map.Campaign?.Name;

            var campaignRelease = getPointsReleaseDate(validation);

            foreach (var (time, login) in timeLoginPairs)
            {
                var rank = worstRanks[time];

                var loginSkillpoints = (int)Math.Ceiling((totalRecordCount - rank) * 100f / rank);

                var wr = timeLoginPairs[0].Time;
                var wrPb = wr * 1f / time;
                var activityPoints = (int)Math.Round(1000 * Math.Exp(totalRecordCount * (wrPb - 1)));

                if (!isDefaultCar && validation.UserId == login && campaignRelease.HasValue)
                {
                    var validationTimestampInSeconds = validation.DrivenAt.ToUnixTimeSeconds();
                    var titlePackReleaseTimestampInSeconds = campaignRelease.Value.ToUnixTimeSeconds();
                    var validationAge = validationTimestampInSeconds - titlePackReleaseTimestampInSeconds;
                    var extraActivityPoints = (int)Math.Round(100 + validationAge / 86400f * 10);
                    activityPoints += extraActivityPoints;
                }

                if (isDefaultCar)
                {
                    if (!playerDefaultCarSkillpoints.ContainsKey(login))
                    {
                        playerDefaultCarSkillpoints[login] = 0;
                    }
                    playerDefaultCarSkillpoints[login] += loginSkillpoints;

                    if (!playerDefaultCarActivityPoints.ContainsKey(login))
                    {
                        playerDefaultCarActivityPoints[login] = 0;
                    }
                    playerDefaultCarActivityPoints[login] += activityPoints;

                    if (isMainCampaign)
                    {
                        if (!playerDefaultCarCompleted.ContainsKey(login))
                        {
                            playerDefaultCarCompleted[login] = 0;
                        }
                        playerDefaultCarCompleted[login] += 1;
                    }

                    if (!combSkillpoints.ContainsKey(login))
                    {
                        combSkillpoints[login] = 0;
                    }
                    combSkillpoints[login] += loginSkillpoints;

                    if (!combActivityPoints.ContainsKey(login))
                    {
                        combActivityPoints[login] = 0;
                    }
                    combActivityPoints[login] += activityPoints;

                    if (isMainCampaign)
                    {
                        if (!combCompleted.ContainsKey(login))
                        {
                            combCompleted[login] = 0;
                        }
                        combCompleted[login] += 1;
                    }
                }
                else
                {
                    if (!playerEnvimixSkillpoints.ContainsKey(login))
                    {
                        playerEnvimixSkillpoints[login] = 0;
                    }
                    playerEnvimixSkillpoints[login] += loginSkillpoints;

                    if (!playerEnvimixActivityPoints.ContainsKey(login))
                    {
                        playerEnvimixActivityPoints[login] = 0;
                    }
                    playerEnvimixActivityPoints[login] += activityPoints;

                    if (isMainCampaign)
                    {
                        if (!playerEnvimixCompleted.ContainsKey(login))
                        {
                            playerEnvimixCompleted[login] = 0;
                        }
                        playerEnvimixCompleted[login] += 1;
                    }

                    if (!ecombSkillpoints.ContainsKey(login))
                    {
                        ecombSkillpoints[login] = 0;
                    }
                    ecombSkillpoints[login] += loginSkillpoints;

                    if (!ecombActivityPoints.ContainsKey(login))
                    {
                        ecombActivityPoints[login] = 0;
                    }
                    ecombActivityPoints[login] += activityPoints;

                    if (isMainCampaign)
                    {
                        if (!ecombCompleted.ContainsKey(login))
                        {
                            ecombCompleted[login] = 0;
                        }
                        ecombCompleted[login] += 1;
                    }
                }
            }
        }

        // NEW RULE: unfinished combinations cannot be rated

        var envimixMostSkillpoints = playerEnvimixSkillpoints
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key)
            .Select(x => new PlayerScore
            {
                Login = x.Key,
                Score = x.Value
            })
            .ToList();

        var envimixMostActivityPoints = playerEnvimixActivityPoints
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key)
            .Select(x => new PlayerScore
            {
                Login = x.Key,
                Score = x.Value
            })
            .ToList();

        var envimixCompletion = playerEnvimixCompleted
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key)
            .Select(x => new PlayerCompletion
            {
                Login = x.Key,
                Score = totalCombinations.EnvimixCount == 0 ? 0 : (float)x.Value / totalCombinations.EnvimixCount
            })
            .ToList();

        var defaultCarMostSkillpoints = !hasDefaultCar ? [] : playerDefaultCarSkillpoints
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key)
            .Select(x => new PlayerScore
            {
                Login = x.Key,
                Score = x.Value
            })
            .ToList();

        var defaultCarMostActivityPoints = !hasDefaultCar ? [] : playerDefaultCarActivityPoints
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key)
            .Select(x => new PlayerScore
            {
                Login = x.Key,
                Score = x.Value
            })
            .ToList();

        var defaultCarCompletion = !hasDefaultCar ? [] : playerDefaultCarCompleted
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key)
            .Select(x => new PlayerCompletion
            {
                Login = x.Key,
                Score = totalCombinations.DefaultCarCount == 0 ? 0 : (float)x.Value / totalCombinations.DefaultCarCount
            })
            .ToList();

        var globalMostSkillpoints = !hasDefaultCar ? [] : playerEnvimixSkillpoints
            .Concat(playerDefaultCarSkillpoints)
            .GroupBy(x => x.Key)
            .Select(g => new PlayerScore
            {
                Login = g.Key,
                Score = g.Sum(x => x.Value)
            })
            .OrderByDescending(x => x.Score)
            .ToList();

        var globalMostActivityPoints = !hasDefaultCar ? [] : playerEnvimixActivityPoints
            .Concat(playerDefaultCarActivityPoints)
            .GroupBy(x => x.Key)
            .Select(g => new PlayerScore
            {
                Login = g.Key,
                Score = g.Sum(x => x.Value)
            })
            .OrderByDescending(x => x.Score)
            .ToList();

        var globalCompletion = !hasDefaultCar ? [] : playerEnvimixCompleted
            .Concat(playerDefaultCarCompleted)
            .GroupBy(x => x.Key)
            .Select(g => new PlayerCompletion
            {
                Login = g.Key,
                Score = totalCombinations.TotalCount == 0 ? 0 : (float)g.Sum(x => x.Value) / totalCombinations.TotalCount
            })
            .OrderByDescending(x => x.Score)
            .ToList();

        var envimixCompletionPercentages = envimixCarValidationCounts
            .ToDictionary(
                kvp => kvp.Key,
                kvp =>
                {
                    var count = totalCombinations.GetEnvimixCarCountForCombination(kvp.Key);
                    return count == 0 ? 0f : (float)kvp.Value / count;
                });

        var defaultCarCompletionPercentages = !hasDefaultCar ? [] : defaultCarValidationCounts
            .ToDictionary(
                kvp => kvp.Key,
                kvp =>
                {
                    var count = totalCombinations.GetDefaultCarCountForCombination(kvp.Key);
                    return count == 0 ? 0f : (float)kvp.Value / count;
                });

        var globalCompletionPercentages = !hasDefaultCar ? [] : envimixCarValidationCounts
            .Keys.Union(defaultCarValidationCounts.Keys)
            .ToDictionary(
                carId => carId,
                carId =>
                {
                    var envimixCount = totalCombinations.GetEnvimixCarCountForCombination(carId);
                    var defaultCarCount = totalCombinations.GetDefaultCarCountForCombination(carId);
                    var totalCount = envimixCount + defaultCarCount;
                    var completed = envimixCarValidationCounts.GetValueOrDefault(carId) + defaultCarValidationCounts.GetValueOrDefault(carId);
                    return totalCount == 0 ? 0f : (float)completed / totalCount;
                });

        var envimixCombinationMostSkillpoints = playerEnvimixCombinationSkillpoints
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value
                    .OrderByDescending(x => x.Value)
                    .ThenBy(x => x.Key)
                    .Select(x => new PlayerScore
                    {
                        Login = x.Key,
                        Score = x.Value
                    })
                    .ToList()
            );

        var envimixCombinationMostActivityPoints = playerEnvimixCombinationActivityPoints
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value
                    .OrderByDescending(x => x.Value)
                    .ThenBy(x => x.Key)
                    .Select(x => new PlayerScore
                    {
                        Login = x.Key,
                        Score = x.Value
                    })
                    .ToList()
            );

        var envimixCombinationCompletion = playerEnvimixCombinationCompleted
            .ToDictionary(
                kvp => kvp.Key,
                kvp =>
                {
                    var count = totalCombinations.GetEnvimixCarCountForCombination(kvp.Key);
                    return kvp.Value
                        .OrderByDescending(x => x.Value)
                        .ThenBy(x => x.Key)
                        .Select(x => new PlayerCompletion
                        {
                            Login = x.Key,
                            Score = count == 0 ? 0 : (float)x.Value / count
                        })
                        .ToList();
                }
            );

        var defaultCarCombinationMostSkillpoints = !hasDefaultCar ? [] : playerDefaultCarCombinationSkillpoints
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value
                    .OrderByDescending(x => x.Value)
                    .ThenBy(x => x.Key)
                    .Select(x => new PlayerScore
                    {
                        Login = x.Key,
                        Score = x.Value
                    })
                    .ToList()
            );

        var defaultCarCombinationMostActivityPoints = !hasDefaultCar ? [] : playerDefaultCarCombinationActivityPoints
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value
                    .OrderByDescending(x => x.Value)
                    .ThenBy(x => x.Key)
                    .Select(x => new PlayerScore
                    {
                        Login = x.Key,
                        Score = x.Value
                    })
                    .ToList()
            );

        var defaultCarCombinationCompletion = !hasDefaultCar ? [] : playerDefaultCarCombinationCompleted
            .ToDictionary(
                kvp => kvp.Key,
                kvp =>
                {
                    var count = totalCombinations.GetDefaultCarCountForCombination(kvp.Key);
                    return kvp.Value
                        .OrderByDescending(x => x.Value)
                        .ThenBy(x => x.Key)
                        .Select(x => new PlayerCompletion
                        {
                            Login = x.Key,
                            Score = count == 0 ? 0 : (float)x.Value / count
                        })
                        .ToList();
                }
            );

        var globalCombinationMostSkillpoints = !hasDefaultCar ? [] : playerDefaultCarCombinationSkillpoints
            .Concat(playerEnvimixCombinationSkillpoints)
            .GroupBy(x => x.Key)
            .ToDictionary(
                g => g.Key,
                g => g.SelectMany(x => x.Value)
                    .GroupBy(x => x.Key)
                    .Select(gg => new PlayerScore
                    {
                        Login = gg.Key,
                        Score = gg.Sum(x => x.Value)
                    })
                    .OrderByDescending(x => x.Score)
                    .ToList()
            );

        var globalCombinationMostActivityPoints = !hasDefaultCar ? [] : playerDefaultCarCombinationActivityPoints
            .Concat(playerEnvimixCombinationActivityPoints)
            .GroupBy(x => x.Key)
            .ToDictionary(
                g => g.Key,
                g => g.SelectMany(x => x.Value)
                    .GroupBy(x => x.Key)
                    .Select(gg => new PlayerScore
                    {
                        Login = gg.Key,
                        Score = gg.Sum(x => x.Value)
                    })
                    .OrderByDescending(x => x.Score)
                    .ToList()
            );

        var globalCombinationCompletion = !hasDefaultCar ? [] : playerDefaultCarCombinationCompleted
            .Concat(playerEnvimixCombinationCompleted)
            .GroupBy(x => x.Key)
            .ToDictionary(
                g => g.Key,
                g => g.SelectMany(x => x.Value)
                    .GroupBy(x => x.Key)
                    .Select(gg => new PlayerCompletion
                    {
                        Login = gg.Key,
                        Score = totalCombinations.GetTotalCountForCombination(g.Key) == 0 ? 0 : (float)gg.Sum(x => x.Value) / totalCombinations.GetTotalCountForCombination(g.Key)
                    })
                    .OrderByDescending(x => x.Score)
                    .ToList()
            );

        var calculationElapsed = Stopwatch.GetElapsedTime(calculationStartTimestamp);
        logger.LogInformation("Title stats calculated in {ElapsedMilliseconds} ms", calculationElapsed.TotalMilliseconds);

        var players = await cache.GetOrCreateAsync($"TitleStatsPlayers_{titleId}", async entry =>
        {
            return await userService.GetTitleUserInfosAsync((hasDefaultCar ? globalCompletion : envimixCompletion).Select(x => x.Login), cancellationToken);
        }, new() { Expiration = TimeSpan.FromHours(1) }, tags: ["user"], cancellationToken: cancellationToken);

        return TypedResults.Ok(new TitleStats
        {
            EnvimixCompletionPercentage = totalCombinations.EnvimixCount == 0 ? 0 : (float)envimixValidationCount / totalCombinations.EnvimixCount,
            DefaultCarCompletionPercentage = totalCombinations.DefaultCarCount == 0 ? 0 : (float)defaultCarValidationCount / totalCombinations.DefaultCarCount,
            GlobalCompletionPercentage = !hasDefaultCar || totalCombinations.TotalCount == 0 ? 0 : (float)(envimixValidationCount + defaultCarValidationCount) / totalCombinations.TotalCount,
            EnvimixCompletionPercentages = envimixCompletionPercentages,
            DefaultCarCompletionPercentages = defaultCarCompletionPercentages,
            GlobalCompletionPercentages = globalCompletionPercentages,
            Players = players,
            Stars = stars,
            Combinations = mapCombinations,
            EnvimixMostSkillpoints = envimixMostSkillpoints,
            EnvimixMostActivityPoints = envimixMostActivityPoints,
            EnvimixCompletion = envimixCompletion,
            DefaultCarMostSkillpoints = defaultCarMostSkillpoints,
            DefaultCarMostActivityPoints = defaultCarMostActivityPoints,
            DefaultCarCompletion = defaultCarCompletion,
            GlobalMostSkillpoints = globalMostSkillpoints,
            GlobalMostActivityPoints = globalMostActivityPoints,
            GlobalCompletion = globalCompletion,
            CombinationRecordCount = combinationRecordCount,
            EnvimixCombinationMostSkillpoints = envimixCombinationMostSkillpoints,
            EnvimixCombinationMostActivityPoints = envimixCombinationMostActivityPoints,
            EnvimixCombinationCompletion = envimixCombinationCompletion,
            DefaultCarCombinationMostSkillpoints = defaultCarCombinationMostSkillpoints,
            DefaultCarCombinationMostActivityPoints = defaultCarCombinationMostActivityPoints,
            DefaultCarCombinationCompletion = defaultCarCombinationCompletion,
            GlobalCombinationMostSkillpoints = globalCombinationMostSkillpoints,
            GlobalCombinationMostActivityPoints = globalCombinationMostActivityPoints,
            GlobalCombinationCompletion = globalCombinationCompletion
        });
    }
}
