using FlooringManager.Domain.Jobs;

namespace FlooringManager.Application.Jobs;

/// <summary>
/// The job status workflow. Free-form status edits are not allowed; a crew moves a
/// job forward one step at a time.
/// </summary>
/// <remarks>
/// <code>
/// Scheduled  → InProgress | Cancelled
/// InProgress → Waiting | Completed | Cancelled
/// Waiting    → InProgress | Cancelled
/// Completed, Cancelled: final
/// </code>
/// Completed is final on purpose: invoicing (Phase 8) keys off it, and reopening a
/// completed job is an office decision that deserves its own explicit action later.
/// </remarks>
public static class JobTransitions
{
    private static readonly IReadOnlyDictionary<JobStatus, JobStatus[]> Allowed =
        new Dictionary<JobStatus, JobStatus[]>
        {
            [JobStatus.Scheduled] = [JobStatus.InProgress, JobStatus.Cancelled],
            [JobStatus.InProgress] = [JobStatus.Waiting, JobStatus.Completed, JobStatus.Cancelled],
            [JobStatus.Waiting] = [JobStatus.InProgress, JobStatus.Cancelled],
            [JobStatus.Completed] = [],
            [JobStatus.Cancelled] = []
        };

    public static IReadOnlyList<JobStatus> From(JobStatus status) =>
        Allowed.TryGetValue(status, out var next) ? next : [];

    public static bool CanMove(JobStatus from, JobStatus to) => From(from).Contains(to);
}
