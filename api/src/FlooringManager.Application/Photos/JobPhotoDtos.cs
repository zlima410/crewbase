using System.ComponentModel.DataAnnotations;
using FlooringManager.Domain.Jobs;

namespace FlooringManager.Application.Photos;

public sealed record CreateJobPhotoRequest(
    [Required] string ContentType,
    [Range(1, PhotoRules.MaxBytes)] long ByteSize,
    [Required] PhotoCategory? Category,
    [MaxLength(JobPhoto.MaxCaptionLength)] string? Caption) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!PhotoRules.TryGetExtension(ContentType, out _))
            yield return new ValidationResult(
                $"Photos must be one of: {string.Join(", ", PhotoRules.AllowedContentTypes)}.",
                [nameof(ContentType)]);
    }
}

/// <summary>
/// Where to send the bytes. The client PUTs the file to <see cref="UploadUrl"/> with
/// this exact content type, then calls the complete endpoint.
/// </summary>
public sealed record CreateJobPhotoResponse(Guid PhotoId, Uri UploadUrl, string ContentType);

public sealed record JobPhotoResponse(
    Guid Id,
    Guid JobId,
    PhotoCategory Category,
    string? Caption,
    string ContentType,
    long ByteSize,
    Guid UploadedByUserId,
    string UploadedByName,
    DateTimeOffset CreatedAt,
    // Short-lived signed link; null if Storage could not sign it.
    Uri? Url);

public enum PhotoOutcome
{
    Ok,
    JobNotFound,
    PhotoNotFound,
    StorageUnavailable,
    UploadMissing,
    UploadMismatch
}

public sealed record PhotoResult<T>(PhotoOutcome Outcome, T? Value = default, string? Detail = null)
{
    public static PhotoResult<T> Fail(PhotoOutcome outcome, string? detail = null) => new(outcome, default, detail);
}
