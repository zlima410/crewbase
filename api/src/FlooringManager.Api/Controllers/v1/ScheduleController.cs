using FlooringManager.Application.Scheduling;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FlooringManager.Api.Controllers.v1;

[ApiController]
[Route("api/v1/schedule")]
[Authorize]
public sealed class ScheduleController(IScheduleService schedule) : ControllerBase
{
    /// <summary>
    /// Jobs scheduled between two of the company's local calendar days, inclusive.
    /// </summary>
    /// <param name="from">First day, <c>YYYY-MM-DD</c>.</param>
    /// <param name="to">Last day, <c>YYYY-MM-DD</c>.</param>
    [HttpGet]
    public async Task<ActionResult<ScheduleResponse>> Get(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken ct)
    {
        if (from is null || to is null)
            return RangeProblem("Both 'from' and 'to' are required, as YYYY-MM-DD.");

        if (to < from)
            return RangeProblem("'to' must not be before 'from'.");

        if (to.Value.DayNumber - from.Value.DayNumber + 1 > ScheduleWindow.MaxDays)
            return RangeProblem($"A schedule request may cover at most {ScheduleWindow.MaxDays} days.");

        return Ok(await schedule.GetAsync(from.Value, to.Value, ct));
    }

    private ActionResult RangeProblem(string detail) =>
        Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid schedule range.", detail: detail);
}
