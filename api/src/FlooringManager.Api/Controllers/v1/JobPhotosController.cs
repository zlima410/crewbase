using FlooringManager.Application.Photos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FlooringManager.Api.Controllers.v1;

/// <summary>
/// Three-call upload (ADR-010): POST to get a signed URL, PUT the bytes to Storage,
/// then POST .../complete. The API never receives the image itself.
/// </summary>
[ApiController]
[Route("api/v1/jobs/{jobId:guid}/photos")]
[Authorize]
public sealed class JobPhotosController(IJobPhotoService photos) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<JobPhotoResponse>>> List(Guid jobId, CancellationToken ct) =>
        ToAction(await photos.ListAsync(jobId, ct), Ok);

    [HttpPost]
    public async Task<ActionResult<CreateJobPhotoResponse>> Start(
        Guid jobId, [FromBody] CreateJobPhotoRequest request, CancellationToken ct) =>
        ToAction(await photos.StartUploadAsync(jobId, request, ct),
            value => StatusCode(StatusCodes.Status201Created, value));

    [HttpPost("{photoId:guid}/complete")]
    public async Task<ActionResult<JobPhotoResponse>> Complete(Guid jobId, Guid photoId, CancellationToken ct) =>
        ToAction(await photos.CompleteUploadAsync(jobId, photoId, ct), Ok);

    private ActionResult ToAction<T>(PhotoResult<T> result, Func<T, ActionResult> onOk) =>
        result.Outcome switch
        {
            PhotoOutcome.Ok => onOk(result.Value!),
            PhotoOutcome.JobNotFound or PhotoOutcome.PhotoNotFound => NotFound(),
            PhotoOutcome.StorageUnavailable => Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Photo storage is not configured.",
                detail: "Photos can't be uploaded until Supabase Storage is set up for this server."),
            PhotoOutcome.UploadMissing or PhotoOutcome.UploadMismatch => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Photo upload is not complete.",
                detail: result.Detail),
            _ => throw new InvalidOperationException($"Unexpected photo outcome {result.Outcome}.")
        };
}
