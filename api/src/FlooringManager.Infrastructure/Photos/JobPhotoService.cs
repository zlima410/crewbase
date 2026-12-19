using FlooringManager.Application.Auth;
using FlooringManager.Application.Common;
using FlooringManager.Application.Photos;
using FlooringManager.Domain.Jobs;
using FlooringManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FlooringManager.Infrastructure.Photos;

public sealed class JobPhotoService(
    ApplicationDbContext db,
    ICurrentUserService currentUserService,
    IPhotoStorage storage,
    TimeProvider timeProvider,
    ILogger<JobPhotoService> logger) : IJobPhotoService
{
    public async Task<PhotoResult<CreateJobPhotoResponse>> StartUploadAsync(
        Guid jobId, CreateJobPhotoRequest request, CancellationToken ct)
    {
        var user = await currentUserService.RequireAsync(ct);

        if (!await JobExistsAsync(user.CompanyId, jobId, ct))
            return PhotoResult<CreateJobPhotoResponse>.Fail(PhotoOutcome.JobNotFound);

        if (!storage.IsConfigured)
            return PhotoResult<CreateJobPhotoResponse>.Fail(PhotoOutcome.StorageUnavailable);

        // Validated by the request already; this also gives us the canonical extension.
        PhotoRules.TryGetExtension(request.ContentType, out var extension);
        var contentType = request.ContentType.Trim().ToLowerInvariant();

        var photo = new JobPhoto
        {
            Id = Guid.NewGuid(),
            CompanyId = user.CompanyId,
            JobId = jobId,
            Category = request.Category!.Value,
            Caption = OptionalText.Normalize(request.Caption),
            ContentType = contentType,
            ByteSize = request.ByteSize,
            Status = PhotoStatus.Pending,
            UploadedByUserId = user.UserId,
            CreatedAt = timeProvider.GetUtcNow()
        };
        photo.StoragePath = JobPhoto.PathFor(user.CompanyId, jobId, photo.Id, extension);

        // Sign first: if Storage is down there is no row to clean up.
        var uploadUrl = await storage.CreateSignedUploadUrlAsync(photo.StoragePath, ct);

        db.JobPhotos.Add(photo);
        await db.SaveChangesAsync(ct);

        return new PhotoResult<CreateJobPhotoResponse>(
            PhotoOutcome.Ok, new CreateJobPhotoResponse(photo.Id, uploadUrl, contentType));
    }

    public async Task<PhotoResult<JobPhotoResponse>> CompleteUploadAsync(Guid jobId, Guid photoId, CancellationToken ct)
    {
        var user = await currentUserService.RequireAsync(ct);

        if (!await JobExistsAsync(user.CompanyId, jobId, ct))
            return PhotoResult<JobPhotoResponse>.Fail(PhotoOutcome.JobNotFound);

        var photo = await db.JobPhotos
            .ForCompany(user.CompanyId)
            .FirstOrDefaultAsync(p => p.Id == photoId && p.JobId == jobId, ct);

        if (photo is null) return PhotoResult<JobPhotoResponse>.Fail(PhotoOutcome.PhotoNotFound);

        if (!storage.IsConfigured)
            return PhotoResult<JobPhotoResponse>.Fail(PhotoOutcome.StorageUnavailable);

        if (photo.Status == PhotoStatus.Pending)
        {
            var info = await storage.GetInfoAsync(photo.StoragePath, ct);

            if (info is null)
                return PhotoResult<JobPhotoResponse>.Fail(
                    PhotoOutcome.UploadMissing, "No uploaded file was found for this photo. Upload it, then try again.");

            // The signed URL can't bind size or type, so this is where a mismatch is
            // caught. The object and row are removed so nothing unverified lingers.
            var typeMatches = info.ContentType is null
                || string.Equals(info.ContentType, photo.ContentType, StringComparison.OrdinalIgnoreCase);

            if (info.Size != photo.ByteSize || !typeMatches)
            {
                logger.LogWarning(
                    "Photo {PhotoId} upload mismatch: declared {DeclaredSize} bytes {DeclaredType}, stored {StoredSize} bytes {StoredType}",
                    photo.Id, photo.ByteSize, photo.ContentType, info.Size, info.ContentType);

                await storage.DeleteAsync([photo.StoragePath], ct);
                db.JobPhotos.Remove(photo);
                await db.SaveChangesAsync(ct);

                return PhotoResult<JobPhotoResponse>.Fail(
                    PhotoOutcome.UploadMismatch, "The uploaded file doesn't match what was declared. Start the upload again.");
            }

            photo.Status = PhotoStatus.Ready;
            photo.CompletedAt = timeProvider.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }

        var urls = await storage.CreateSignedDownloadUrlsAsync([photo.StoragePath], PhotoRules.DownloadUrlLifetime, ct);
        var author = await AuthorNameAsync(photo.UploadedByUserId, ct);

        return new PhotoResult<JobPhotoResponse>(PhotoOutcome.Ok, ToResponse(photo, author, urls.GetValueOrDefault(photo.StoragePath)));
    }

    public async Task<PhotoResult<IReadOnlyList<JobPhotoResponse>>> ListAsync(Guid jobId, CancellationToken ct)
    {
        var user = await currentUserService.RequireAsync(ct);

        if (!await JobExistsAsync(user.CompanyId, jobId, ct))
            return PhotoResult<IReadOnlyList<JobPhotoResponse>>.Fail(PhotoOutcome.JobNotFound);

        var rows = await db.JobPhotos
            .AsNoTracking()
            .ForCompany(user.CompanyId)
            .Where(p => p.JobId == jobId && p.Status == PhotoStatus.Ready)
            .Join(db.Users, p => p.UploadedByUserId, u => u.Id, (p, u) => new { p, Name = u.FirstName + " " + u.LastName })
            .OrderBy(x => x.p.CreatedAt)
            .ThenBy(x => x.p.Id)
            .ToListAsync(ct);

        IReadOnlyDictionary<string, Uri> urls = rows.Count == 0 || !storage.IsConfigured
            ? new Dictionary<string, Uri>()
            : await storage.CreateSignedDownloadUrlsAsync(
                rows.Select(r => r.p.StoragePath).ToList(), PhotoRules.DownloadUrlLifetime, ct);

        IReadOnlyList<JobPhotoResponse> items = rows
            .Select(r => ToResponse(r.p, r.Name, urls.GetValueOrDefault(r.p.StoragePath)))
            .ToList();

        return new PhotoResult<IReadOnlyList<JobPhotoResponse>>(PhotoOutcome.Ok, items);
    }

    public async Task<int> SweepStalePendingAsync(CancellationToken ct)
    {
        if (!storage.IsConfigured) return 0;

        var cutoff = timeProvider.GetUtcNow() - PhotoRules.PendingLifetime;

        // Deliberately unscoped: this is a system job across every company.
        var stale = await db.JobPhotos
            .Where(p => p.Status == PhotoStatus.Pending && p.CreatedAt < cutoff)
            .OrderBy(p => p.CreatedAt)
            .Take(200)
            .ToListAsync(ct);

        if (stale.Count == 0) return 0;

        await storage.DeleteAsync(stale.Select(p => p.StoragePath).ToList(), ct);
        db.JobPhotos.RemoveRange(stale);
        await db.SaveChangesAsync(ct);

        return stale.Count;
    }

    private Task<bool> JobExistsAsync(Guid companyId, Guid jobId, CancellationToken ct) =>
        db.Jobs.AsNoTracking().ForCompany(companyId).AnyAsync(j => j.Id == jobId, ct);

    private async Task<string> AuthorNameAsync(Guid userId, CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.FirstName + " " + u.LastName)
            .FirstOrDefaultAsync(ct) ?? string.Empty;

    private static JobPhotoResponse ToResponse(JobPhoto p, string uploadedBy, Uri? url) =>
        new(p.Id, p.JobId, p.Category, p.Caption, p.ContentType, p.ByteSize,
            p.UploadedByUserId, uploadedBy, p.CreatedAt, url);
}
