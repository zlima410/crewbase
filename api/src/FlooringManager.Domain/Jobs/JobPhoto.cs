using FlooringManager.Domain.Shared;

namespace FlooringManager.Domain.Jobs;

/// <summary>
/// Metadata for a job photo whose bytes live in Supabase Storage (ADR-010). A row
/// starts Pending when an upload URL is issued and becomes Ready once the API has
/// confirmed the object exists and matches what was declared.
/// </summary>
public sealed class JobPhoto : ITenantOwned
{
    public const int MaxCaptionLength = 500;

    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid JobId { get; set; }

    /// <summary>Server-chosen: company/{companyId}/job/{jobId}/{photoId}.{ext}.</summary>
    public string StoragePath { get; set; } = string.Empty;

    public PhotoCategory Category { get; set; } = PhotoCategory.Other;
    public string? Caption { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public long ByteSize { get; set; }
    public PhotoStatus Status { get; set; } = PhotoStatus.Pending;

    public Guid UploadedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public static string PathFor(Guid companyId, Guid jobId, Guid photoId, string extension) =>
        $"company/{companyId}/job/{jobId}/{photoId}.{extension}";
}

public enum PhotoStatus
{
    Pending = 1,
    Ready = 2
}

/// <summary>Flooring-specific photo buckets, in the order a job usually goes.</summary>
public enum PhotoCategory
{
    Before = 1,
    Prep = 2,
    Installation = 3,
    Sanding = 4,
    Staining = 5,
    Finish = 6,
    Damage = 7,
    After = 8,
    Other = 9
}
