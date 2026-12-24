using EnvimixWebsite.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace EnvimixWebsite.Endpoints;

internal static class TurboEndpoints
{
    private const string TitleId = "Envimix_Turbo@bigbang1112";

    public static void Map(WebApplication app)
    {
        app.MapGet("/turbo/download", DownloadTurboFile);
        app.MapGet("/turbo/download/preview", DownloadPreviewTurboFile);
        app.MapGet("/turbo/maniacode", GetManiaCode);
    }

    private static async Task<Results<PhysicalFileHttpResult, RedirectHttpResult>> DownloadTurboFile(
        ITitleDownloadService titleDownloadService,
        CancellationToken cancellationToken)
    {
        var fallbackFile = await titleDownloadService.GetFallbackFileAsync(TitleId, cancellationToken);

        if (fallbackFile?.PhysicalPath is not null)
        {
            return TypedResults.PhysicalFile(fallbackFile.PhysicalPath, "application/octet-stream", fallbackFile.Name, lastModified: fallbackFile.LastModified, enableRangeProcessing: true);
        }

        return TypedResults.Redirect(TitleDownloadService.GetManiaPlanetUrl(TitleId), permanent: false);
    }

    private static Results<PhysicalFileHttpResult, NotFound> DownloadPreviewTurboFile(IWebHostEnvironment env)
    {
        var fileInfo = TitlePreviews.GetFile(env, TitlePreviews.EnvimixTurbo);

        if (fileInfo?.PhysicalPath is null)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.PhysicalFile(fileInfo.PhysicalPath, "application/octet-stream", fileInfo.Name, lastModified: fileInfo.LastModified, enableRangeProcessing: true);
    }

    private static async Task<ContentHttpResult> GetManiaCode(
        HttpRequest request,
        ITitleDownloadService titleDownloadService,
        CancellationToken cancellationToken)
    {
        var downloadUrl = await titleDownloadService.GetFallbackFileAsync(TitleId, cancellationToken) is null
            ? TitleDownloadService.GetManiaPlanetUrl(TitleId)
            : $"{request.Scheme}://{request.Host}{request.PathBase}/turbo/download";

        var maniaCodeContent = $"""
            ﻿<?xml version="1.0" encoding="utf-8" ?>
            <maniacode noconfirmation="1">
                <install_pack>
                    <name>$fffENVIMIX $ff0Turbo</name>
                    <file>Packs/Envimix_Turbo@bigbang1112.Title.Pack.Gbx</file>
                    <url>{downloadUrl}</url>
                </install_pack>
            </maniacode>
            """;

        return TypedResults.Content(maniaCodeContent, "application/xml");
    }
}
