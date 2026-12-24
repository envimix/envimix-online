using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.FileProviders;

namespace EnvimixWebsite.Services;

public interface ITitleDownloadService
{
    /// <summary>
    /// Returns the self-hosted title pack file if it exists and the title pack cannot be downloaded from ManiaPlanet.
    /// Otherwise null, meaning <see cref="TitleDownloadService.GetManiaPlanetUrl"/> should be used.
    /// </summary>
    Task<IFileInfo?> GetFallbackFileAsync(string titleId, CancellationToken cancellationToken = default);
}

public sealed class TitleDownloadService(
    HttpClient httpClient,
    HybridCache cache,
    IWebHostEnvironment env,
    ILogger<TitleDownloadService> logger) : ITitleDownloadService
{
    /// <summary>
    /// Folder in the content root (mounted in production) with title packs named <c>{titleId}.Title.Pack.Gbx</c>.
    /// </summary>
    private const string FolderName = "TitlePacks";

    private static readonly TimeSpan AvailabilityTimeout = TimeSpan.FromSeconds(5);

    public static string GetManiaPlanetUrl(string titleId)
        => $"https://prod.live.maniaplanet.com/ingame/public/titles/download/{Uri.EscapeDataString(titleId)}.Title.Pack.gbx";

    public async Task<IFileInfo?> GetFallbackFileAsync(string titleId, CancellationToken cancellationToken = default)
    {
        var file = GetFile(titleId);

        // without a file there is nothing to fall back to, so ManiaPlanet doesn't have to be asked
        if (file is null || await IsAvailableOnManiaPlanetAsync(titleId, cancellationToken))
        {
            return null;
        }

        return file;
    }

    private IFileInfo? GetFile(string titleId)
    {
        if (titleId.AsSpan().ContainsAny('/', '\\'))
        {
            return null;
        }

        var fileInfo = env.ContentRootFileProvider.GetFileInfo(Path.Combine(FolderName, $"{titleId}.Title.Pack.Gbx"));
        return fileInfo.Exists && !fileInfo.IsDirectory && fileInfo.PhysicalPath is not null ? fileInfo : null;
    }

    private async Task<bool> IsAvailableOnManiaPlanetAsync(string titleId, CancellationToken cancellationToken)
    {
        return await cache.GetOrCreateAsync($"title:{titleId}:availableOnManiaPlanet", async token =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(AvailabilityTimeout);

            try
            {
                // redirects to the file server are followed, so this covers its availability too
                using var request = new HttpRequestMessage(HttpMethod.Head, GetManiaPlanetUrl(titleId));
                using var response = await httpClient.SendAsync(request, timeout.Token);

                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("Title pack {TitleId} is not available on ManiaPlanet ({StatusCode})", titleId, (int)response.StatusCode);
                }

                return response.IsSuccessStatusCode;
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException && !token.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Unable to reach ManiaPlanet for title pack {TitleId}", titleId);
                return false;
            }
        }, new() { Expiration = TimeSpan.FromMinutes(1) }, cancellationToken: cancellationToken);
    }
}
