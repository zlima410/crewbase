namespace FlooringManager.Application.Jobs;

public interface IJobNoteService
{
    /// <summary>Notes oldest first, or null when the job is not the caller's.</summary>
    Task<IReadOnlyList<JobNoteResponse>?> ListAsync(Guid jobId, CancellationToken ct);

    /// <summary>Appends a note as the caller, or returns null when the job is not theirs.</summary>
    Task<JobNoteResponse?> CreateAsync(Guid jobId, CreateJobNoteRequest request, CancellationToken ct);
}
