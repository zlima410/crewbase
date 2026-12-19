using FlooringManager.Application.Jobs;
using FlooringManager.Domain.Jobs;

namespace FlooringManager.UnitTests.Jobs;

public sealed class JobTransitionsTests
{
    public static TheoryData<JobStatus, JobStatus, bool> Matrix()
    {
        var allowed = new HashSet<(JobStatus, JobStatus)>
        {
            (JobStatus.Scheduled, JobStatus.InProgress),
            (JobStatus.Scheduled, JobStatus.Cancelled),
            (JobStatus.InProgress, JobStatus.Waiting),
            (JobStatus.InProgress, JobStatus.Completed),
            (JobStatus.InProgress, JobStatus.Cancelled),
            (JobStatus.Waiting, JobStatus.InProgress),
            (JobStatus.Waiting, JobStatus.Cancelled)
        };

        var data = new TheoryData<JobStatus, JobStatus, bool>();
        foreach (var from in Enum.GetValues<JobStatus>())
        foreach (var to in Enum.GetValues<JobStatus>())
            if (from != to)
                data.Add(from, to, allowed.Contains((from, to)));
        return data;
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public void EveryPairIsEitherAllowedOrRejected(JobStatus from, JobStatus to, bool expected)
    {
        Assert.Equal(expected, JobTransitions.CanMove(from, to));
    }

    [Fact]
    public void MoveTo_InProgress_SetsActualStartOnlyOnce()
    {
        var first = new DateTimeOffset(2026, 1, 13, 14, 0, 0, TimeSpan.Zero);
        var job = new Job { Status = JobStatus.Scheduled };

        job.MoveTo(JobStatus.InProgress, first);
        job.MoveTo(JobStatus.Waiting, first.AddHours(1));
        job.MoveTo(JobStatus.InProgress, first.AddDays(1));

        Assert.Equal(first, job.ActualStart);
        Assert.Equal(first.AddDays(1), job.UpdatedAt);
        Assert.Null(job.ActualEnd);
    }

    [Fact]
    public void MoveTo_Completed_SetsActualEnd()
    {
        var at = new DateTimeOffset(2026, 1, 15, 23, 0, 0, TimeSpan.Zero);
        var job = new Job { Status = JobStatus.InProgress, ActualStart = at.AddDays(-2) };

        job.MoveTo(JobStatus.Completed, at);

        Assert.Equal(at, job.ActualEnd);
    }
}
