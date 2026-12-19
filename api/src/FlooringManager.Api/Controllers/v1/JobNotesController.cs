using FlooringManager.Application.Jobs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FlooringManager.Api.Controllers.v1;

/// <summary>
/// Append-only field notes. There is intentionally no PUT or DELETE.
/// </summary>
[ApiController]
[Route("api/v1/jobs/{jobId:guid}/notes")]
[Authorize]
public sealed class JobNotesController(IJobNoteService notes) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<JobNoteResponse>>> List(Guid jobId, CancellationToken ct)
    {
        var list = await notes.ListAsync(jobId, ct);
        return list is null ? NotFound() : Ok(list);
    }

    [HttpPost]
    public async Task<ActionResult<JobNoteResponse>> Create(
        Guid jobId, [FromBody] CreateJobNoteRequest request, CancellationToken ct)
    {
        var note = await notes.CreateAsync(jobId, request, ct);
        return note is null ? NotFound() : StatusCode(StatusCodes.Status201Created, note);
    }
}
