namespace FlooringManager.Application.Photos;

/// <summary>What the API will accept as a job photo (ADR-010).</summary>
public static class PhotoRules
{
    /// <summary>
    /// 10 MB. Clients downscale and re-encode before uploading, which puts a typical
    /// phone photo well under 2 MB; this ceiling is for the uncompressed fallback.
    /// </summary>
    public const long MaxBytes = 10 * 1024 * 1024;

    private static readonly IReadOnlyDictionary<string, string> Extensions =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["image/jpeg"] = "jpg",
            ["image/png"] = "png",
            ["image/webp"] = "webp"
        };

    public static IEnumerable<string> AllowedContentTypes => Extensions.Keys;

    public static bool TryGetExtension(string? contentType, out string extension)
    {
        extension = string.Empty;
        if (contentType is null || !Extensions.TryGetValue(contentType.Trim(), out var ext)) return false;
        extension = ext;
        return true;
    }

    /// <summary>How long a pending upload may sit before the sweep removes it.</summary>
    public static readonly TimeSpan PendingLifetime = TimeSpan.FromHours(24);

    /// <summary>How long a download link handed to a client stays valid.</summary>
    public static readonly TimeSpan DownloadUrlLifetime = TimeSpan.FromHours(1);
}
