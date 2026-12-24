using EnvimixWebsite.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Hybrid;
using Octokit;
using System.Security;

namespace EnvimixWebsite.Endpoints;

internal static class TitleEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/titles/{titleId}/download", DownloadTitleFile);
        app.MapGet("/titles/{titleId}/download/preview", DownloadTitlePreviewFile);
        app.MapGet("/titles/{titleId}/maniacode", GetTitleManiaCode);
        app.MapGet("/titles/{titleId}/validations.csv", DownloadTitleValidations);
        app.MapGet("/titles/{titleId}/campaign/validations.csv", DownloadCampaignValidations);
        app.MapGet("/titles/{titleId}/campaigns/{campaignName}/validations.csv", DownloadCampaignValidations);
        app.MapPost("/titles/register", RegisterTitle)
            .RequireAuthorization(Policies.AdminPolicy);
        app.MapPost("/titles/{titleId}/campaigns/display-name", SetCampaignDisplayName)
            .RequireAuthorization(Policies.AdminPolicy);
        app.MapGet("/tm2/scripts/download/{titleId}/latest", DownloadLatestTm2Script);
    }

    private static async Task<IResult> RegisterTitle(
        [FromForm] string titleId,
        IEnvimixService envimixService,
        CancellationToken cancellationToken)
    {
        await envimixService.RegisterTitleAsync(titleId, cancellationToken);
        return TypedResults.LocalRedirect("/titles");
    }

    private static async Task<IResult> SetCampaignDisplayName(
        string titleId,
        [FromForm] string? campaignName,
        [FromForm] string? displayName,
        IEnvimixService envimixService,
        CancellationToken cancellationToken)
    {
        await envimixService.SetCampaignDisplayNameAsync(titleId, campaignName, displayName, cancellationToken);
        return TypedResults.LocalRedirect(TitleUrls.GetCampaign(titleId, campaignName));
    }

    private static async Task<Results<FileContentHttpResult, NotFound>> DownloadTitleValidations(
        string titleId,
        IEnvimixService envimixService,
        CancellationToken cancellationToken)
    {
        var download = await envimixService.GetTitleValidationsCsvAsync(titleId, cancellationToken);
        return download is null
            ? TypedResults.NotFound()
            : TypedResults.File(download.Data, "text/csv; charset=utf-8", download.FileName);
    }

    private static async Task<Results<FileContentHttpResult, NotFound>> DownloadCampaignValidations(
        string titleId,
        string? campaignName,
        IEnvimixService envimixService,
        CancellationToken cancellationToken)
    {
        var download = await envimixService.GetCampaignValidationsCsvAsync(titleId, campaignName, cancellationToken);
        return download is null
            ? TypedResults.NotFound()
            : TypedResults.File(download.Data, "text/csv; charset=utf-8", download.FileName);
    }

    private static async Task<Results<RedirectHttpResult, NotFound>> DownloadLatestTm2Script(
        string titleId,
        IGitHubClient gitHubClient,
        HybridCache cache)
    {
        var downloadUrl = await cache.GetOrCreateAsync($"tm2:scripts:download:{titleId}:latest", async _ =>
        {
            var releases = await gitHubClient.Repository.Release.GetAll("envimix", "envimix");
            var release = releases
                .Where(release => !release.Draft && !release.Prerelease)
                .OrderByDescending(release => release.PublishedAt ?? release.CreatedAt)
                .FirstOrDefault();

            if (release is null)
            {
                return null;
            }

            var expectedPrefix = $"ENVIMIX.{titleId}.";
            var asset = (await gitHubClient.Repository.Release.GetAllAssets("envimix", "envimix", release.Id))
                .FirstOrDefault(asset => asset.Name.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase)
                    && asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
            return asset?.BrowserDownloadUrl;
        }, new HybridCacheEntryOptions { Expiration = TimeSpan.FromMinutes(5) });

        return string.IsNullOrEmpty(downloadUrl)
            ? TypedResults.NotFound()
            : TypedResults.Redirect(downloadUrl, permanent: false);
    }

    /// <summary>
    /// Redirects to ManiaPlanet, or serves the self-hosted title pack when it's not available there.
    /// </summary>
    private static async Task<Results<PhysicalFileHttpResult, RedirectHttpResult, NotFound>> DownloadTitleFile(
        string titleId,
        IEnvimixService envimixService,
        ITitleDownloadService titleDownloadService,
        CancellationToken cancellationToken)
    {
        var title = await envimixService.GetTitleAsync(titleId, cancellationToken);
        if (title?.Downloadable != true)
        {
            return TypedResults.NotFound();
        }

        var fallbackFile = await titleDownloadService.GetFallbackFileAsync(title.Id, cancellationToken);
        if (fallbackFile?.PhysicalPath is not null)
        {
            return TypedResults.PhysicalFile(fallbackFile.PhysicalPath, "application/octet-stream", fallbackFile.Name, lastModified: fallbackFile.LastModified, enableRangeProcessing: true);
        }

        return TypedResults.Redirect(TitleDownloadService.GetManiaPlanetUrl(title.Id), permanent: false);
    }

    private static Results<PhysicalFileHttpResult, NotFound> DownloadTitlePreviewFile(
        string titleId,
        IWebHostEnvironment env)
    {
        var fileInfo = TitlePreviews.GetFile(env, titleId);
        if (fileInfo?.PhysicalPath is null)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.PhysicalFile(fileInfo.PhysicalPath,"application/octet-stream", fileInfo.Name, lastModified: fileInfo.LastModified, enableRangeProcessing: true);
    }

    private static async Task<Results<ContentHttpResult, NotFound>> GetTitleManiaCode(
        string titleId,
        HttpRequest request,
        IEnvimixService envimixService,
        ITitleDownloadService titleDownloadService,
        CancellationToken cancellationToken)
    {
        var title = await envimixService.GetTitleAsync(titleId, cancellationToken);
        if (title?.Downloadable != true)
        {
            return TypedResults.NotFound();
        }

        var displayName = string.IsNullOrWhiteSpace(title.DisplayName) ? title.Id : title.DisplayName;
        var downloadUrl = await titleDownloadService.GetFallbackFileAsync(title.Id, cancellationToken) is null
            ? TitleDownloadService.GetManiaPlanetUrl(title.Id)
            : $"{request.Scheme}://{request.Host}{request.PathBase}{TitleUrls.Get(title.Id)}/download";
        return TypedResults.Content(CreateManiaCode(title.Id, displayName, downloadUrl), "application/xml");
    }

    private static string CreateManiaCode(string titleId, string displayName, string downloadUrl)
        => $"""
            <?xml version="1.0" encoding="utf-8" ?>
            <maniacode noconfirmation="1">
                <install_pack>
                    <name>{SecurityElement.Escape(displayName)}</name>
                    <file>Packs/{SecurityElement.Escape(titleId)}.Title.Pack.Gbx</file>
                    <url>{SecurityElement.Escape(downloadUrl)}</url>
                </install_pack>
            </maniacode>
            """;
}
