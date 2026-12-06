using Microsoft.Extensions.FileProviders;

namespace EnvimixWebsite;

/// <summary>
/// Preview builds of title packs, served from a folder in the content root (mounted in production).
/// </summary>
public static class TitlePreviews
{
    public const string EnvimixTurbo = "Envimix_Turbo@bigbang1112";
    public const string NadeoEnvimix = "Nadeo_Envimix@bigbang1112";

    private static readonly Dictionary<string, string> Folders = new(StringComparer.Ordinal)
    {
        [EnvimixTurbo] = "EnvimixTurboPreview",
        [NadeoEnvimix] = "NadeoEnvimixPreview",
    };

    public static bool IsSupported(string? titleId)
        => titleId is not null && Folders.ContainsKey(titleId);

    /// <summary>
    /// Returns the preview title pack file if the title has preview builds and the file exists, otherwise null.
    /// </summary>
    public static IFileInfo? GetFile(IWebHostEnvironment env, string? titleId)
    {
        if (titleId is null || !Folders.TryGetValue(titleId, out var folder))
        {
            return null;
        }

        var fileInfo = env.ContentRootFileProvider.GetFileInfo(Path.Combine(folder, $"{titleId}.Title.Pack.Gbx"));
        return fileInfo.Exists && !fileInfo.IsDirectory && fileInfo.PhysicalPath is not null ? fileInfo : null;
    }
}
