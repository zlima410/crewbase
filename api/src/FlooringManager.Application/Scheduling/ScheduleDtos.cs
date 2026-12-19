using FlooringManager.Domain.Estimates;
using FlooringManager.Domain.Jobs;

namespace FlooringManager.Application.Scheduling;

/// <summary>
/// A job whose scheduled window overlaps the requested days. Instants are UTC; the
/// client buckets them into days in <see cref="ScheduleResponse.TimeZoneId"/>.
/// </summary>
public sealed record ScheduleItem(
    Guid Id,
    string JobNumber,
    JobStatus Status,
    Guid CustomerId,
    string CustomerName,
    string PropertyAddress,
    DateTimeOffset ScheduledStart,
    DateTimeOffset? ScheduledEnd,
    IReadOnlyList<WorkType> WorkTypes);

public sealed record ScheduleResponse(
    DateOnly From,
    DateOnly To,
    string TimeZoneId,
    IReadOnlyList<ScheduleItem> Items);
