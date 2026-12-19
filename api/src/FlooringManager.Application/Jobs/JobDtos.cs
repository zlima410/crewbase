using System.ComponentModel.DataAnnotations;
using FlooringManager.Domain.Estimates;
using FlooringManager.Domain.Jobs;

namespace FlooringManager.Application.Jobs;

public sealed record JobRoomResponse(
    Guid Id,
    string Name,
    decimal SquareFeet,
    decimal BillableSquareFeet,
    FlooringType FlooringType,
    WorkType WorkType,
    InstallationMethod? InstallationMethod,
    FinishType? FinishType,
    string? Notes,
    int Position);

public sealed record JobResponse(
    Guid Id,
    string JobNumber,
    JobStatus Status,
    Guid EstimateId,
    Guid CustomerId,
    string CustomerName,
    string CustomerPhone,
    string? CustomerEmail,
    Guid PropertyId,
    string PropertyAddress,
    string? PropertyAccessNotes,
    string? Description,
    string? InternalNotes,
    string? CustomerNotes,
    DateTimeOffset? ScheduledStart,
    DateTimeOffset? ScheduledEnd,
    DateTimeOffset? ActualStart,
    DateTimeOffset? ActualEnd,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<JobRoomResponse> Rooms,
    // Statuses this job may move to next, so clients offer only valid actions.
    IReadOnlyList<JobStatus> NextStatuses);

public sealed record JobListItem(
    Guid Id,
    string JobNumber,
    JobStatus Status,
    Guid CustomerId,
    string CustomerName,
    string PropertyAddress,
    DateTimeOffset? ScheduledStart,
    DateTimeOffset? ScheduledEnd,
    DateTimeOffset CreatedAt);

public sealed record JobListResponse(
    IReadOnlyList<JobListItem> Items,
    int Page,
    int PageSize,
    int Total);

/// <summary>
/// Partial update of just the planned dates, which is the only thing the schedule UI
/// touches. Kept separate from <see cref="UpdateJobRequest"/> so rescheduling cannot
/// blank out notes a client did not intend to send.
/// </summary>
public sealed record UpdateJobScheduleRequest(DateTimeOffset? ScheduledStart, DateTimeOffset? ScheduledEnd) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        JobScheduleRules.Validate(ScheduledStart, ScheduledEnd);
}

/// <summary>Full replacement of the job-level editable fields: omitted values clear.</summary>
public sealed record UpdateJobRequest(DateTimeOffset? ScheduledStart, DateTimeOffset? ScheduledEnd, [MaxLength(4000)] string? Description, [MaxLength(4000)] string? InternalNotes, [MaxLength(4000)] string? CustomerNotes) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        JobScheduleRules.Validate(ScheduledStart, ScheduledEnd);
}

internal static class JobScheduleRules
{
    /// <summary>
    /// Either end of the window may be left open, but a closed window must not run
    /// backwards. Compared as instants, so it holds across a DST boundary.
    /// </summary>
    public static IEnumerable<ValidationResult> Validate(DateTimeOffset? start, DateTimeOffset? end)
    {
        if (start is not null && end is not null && end < start)
            yield return new ValidationResult("Scheduled end must not be before scheduled start.", [nameof(UpdateJobScheduleRequest.ScheduledEnd)]);
    }
}

public sealed record UpdateJobStatusRequest([Required] JobStatus? Status);

public enum UpdateJobStatusOutcome { NotFound, Updated, Unchanged, InvalidTransition }

public sealed record UpdateJobStatusResult(UpdateJobStatusOutcome Outcome, JobResponse? Job, JobStatus? From = null);
