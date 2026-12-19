namespace FlooringManager.Application.Scheduling;

/// <summary>
/// Converts an inclusive range of the company's local calendar days into the UTC
/// instants that bound it (ADR-012).
/// </summary>
/// <remarks>
/// A local day is not a fixed 24 hours: the spring-forward day is 23 and the
/// fall-back day is 25. Each boundary is therefore converted on its own, from local
/// midnight, rather than computed as start + N days.
/// </remarks>
public static class ScheduleWindow
{
    /// <summary>The longest range one schedule request may cover.</summary>
    public const int MaxDays = 42;

    /// <returns>
    /// <c>StartUtc</c> is the first instant of <paramref name="from"/>; <c>EndUtc</c>
    /// is the first instant of the day after <paramref name="to"/>, so the range is
    /// half-open: <c>[StartUtc, EndUtc)</c>.
    /// </returns>
    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) ToUtcRange(
        DateOnly from, DateOnly to, TimeZoneInfo zone)
    {
        if (to < from)
            throw new ArgumentException("The range must not end before it starts.", nameof(to));

        return (StartOfDayUtc(from, zone), StartOfDayUtc(to.AddDays(1), zone));
    }

    /// <summary>The first instant of a local calendar day, as UTC.</summary>
    public static DateTimeOffset StartOfDayUtc(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);

        // Some zones move their clocks at midnight, so 00:00 may not exist that day.
        // The day then starts at the first local time that does.
        while (zone.IsInvalidTime(local))
            local = local.AddMinutes(15);

        // If midnight happens twice (fall-back at midnight), the day starts at the
        // first of them, which is the one with the larger offset.
        var offset = zone.IsAmbiguousTime(local)
            ? zone.GetAmbiguousTimeOffsets(local).Max()
            : zone.GetUtcOffset(local);

        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
