namespace FlooringManager.Application.Photos;

/// <summary>What Storage reports about an uploaded object.</summary>
public sealed record StoredObjectInfo(long Size, string? ContentType);

/// <summary>
/// The object store behind job photos. The API never handles photo bytes: it hands
/// out signed URLs and checks what arrived (ADR-010).
/// </summary>
public interface IPhotoStorage
{
    /// <summary>False when no Storage credentials are configured on this host.</summary>
    bool IsConfigured { get; }

    /// <summary>A one-time URL the client PUTs the bytes to. Supabase expires it after 2 hours.</summary>
    Task<Uri> CreateSignedUploadUrlAsync(string path, CancellationToken ct);

    /// <summary>The object's size and type, or null when nothing is at the path.</summary>
    Task<StoredObjectInfo?> GetInfoAsync(string path, CancellationToken ct);

    /// <summary>Short-lived download URLs keyed by path. Paths Storage can't sign are left out.</summary>
    Task<IReadOnlyDictionary<string, Uri>> CreateSignedDownloadUrlsAsync(
        IReadOnlyCollection<string> paths, TimeSpan expiresIn, CancellationToken ct);

    /// <summary>Deletes objects. Missing objects are not an error.</summary>
    Task DeleteAsync(IReadOnlyCollection<string> paths, CancellationToken ct);
}
