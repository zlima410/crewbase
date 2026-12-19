namespace FlooringManager.Application.Photos;

public interface IJobPhotoService
{
    /// <summary>Step 1 of 3: allocate a Pending row and a signed upload URL.</summary>
    Task<PhotoResult<CreateJobPhotoResponse>> StartUploadAsync(Guid jobId, CreateJobPhotoRequest request, CancellationToken ct);

    /// <summary>Step 3 of 3: confirm the bytes arrived as declared and mark the photo Ready. Idempotent.</summary>
    Task<PhotoResult<JobPhotoResponse>> CompleteUploadAsync(Guid jobId, Guid photoId, CancellationToken ct);

    /// <summary>Ready photos, oldest first, each with a short-lived download URL.</summary>
    Task<PhotoResult<IReadOnlyList<JobPhotoResponse>>> ListAsync(Guid jobId, CancellationToken ct);

    /// <summary>Removes Pending rows older than <see cref="PhotoRules.PendingLifetime"/> and their objects.</summary>
    Task<int> SweepStalePendingAsync(CancellationToken ct);
}
