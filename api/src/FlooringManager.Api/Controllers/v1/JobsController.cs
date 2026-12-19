using FlooringManager.Application.Jobs;
using FlooringManager.Domain.Jobs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FlooringManager.Api.Controllers.v1;

[ApiController]
[Route("api/v1/jobs")]
[Authorize]
public sealed class JobsController(IJobService jobs) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<JobListResponse>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] JobStatus? status = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default) =>
        Ok(await jobs.ListAsync(page, pageSize, status, search, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<JobResponse>> Get(Guid id, CancellationToken ct)
    {
        var job = await jobs.GetAsync(id, ct);
        return job is null ? NotFound() : Ok(job);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<JobResponse>> Update(Guid id, [FromBody] UpdateJobRequest request, CancellationToken ct)
    {
        var job = await jobs.UpdateAsync(id, request, ct);
        return job is null ? NotFound() : Ok(job);
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<JobResponse>> UpdateStatus(
        Guid id, [FromBody] UpdateJobStatusRequest request, CancellationToken ct)
    {
        var result = await jobs.UpdateStatusAsync(id, request.Status!.Value, ct);
        return result.Outcome switch
        {
            UpdateJobStatusOutcome.NotFound => NotFound(),
            UpdateJobStatusOutcome.InvalidTransition => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Job status cannot change.",
                detail: $"A {result.From} job cannot move to {request.Status}."),
            _ => Ok(result.Job)
        };
    }

    [HttpPatch("{id:guid}/schedule")]
    public async Task<ActionResult<JobResponse>> UpdateSchedule(Guid id, [FromBody] UpdateJobScheduleRequest request, CancellationToken ct)
    {
        var job = await jobs.UpdateScheduleAsync(id, request, ct);
        return job is null ? NotFound() : Ok(job);
    }
}
