namespace FlooringManager.Application.Scheduling;

public interface IScheduleService
{
    /// <summary>
    /// Jobs scheduled on any day from <paramref name="from"/> to <paramref name="to"/>
    /// inclusive, where days are the company's local calendar days. Cancelled jobs
    /// are left out.
    /// </summary>
    Task<ScheduleResponse> GetAsync(DateOnly from, DateOnly to, CancellationToken ct);
}
