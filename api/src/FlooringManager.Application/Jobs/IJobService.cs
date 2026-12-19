using FlooringManager.Domain.Jobs;

namespace FlooringManager.Application.Jobs;

public interface IJobService
{
    Task<JobResponse?> GetAsync(Guid id, CancellationToken ct);
    Task<JobResponse?> GetByEstimateIdAsync(Guid estimateId, CancellationToken ct);
    Task<JobListResponse> ListAsync(int page, int pageSize, JobStatus? status, string? search, CancellationToken ct);
    Task<JobResponse?> UpdateAsync(Guid id, UpdateJobRequest request, CancellationToken ct);
    Task<UpdateJobStatusResult> UpdateStatusAsync(Guid id, JobStatus status, CancellationToken ct);
    Task<JobResponse?> UpdateScheduleAsync(Guid id, UpdateJobScheduleRequest request, CancellationToken ct);
}
