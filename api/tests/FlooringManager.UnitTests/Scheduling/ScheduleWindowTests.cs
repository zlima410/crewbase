using FlooringManager.Application.Companies;
using FlooringManager.Application.Scheduling;

namespace FlooringManager.UnitTests.Scheduling;

public sealed class ScheduleWindowTests
{
    private static readonly TimeZoneInfo Chicago = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");

    [Fact]
    public void OrdinaryWeek_StartsAndEndsAtLocalMidnight()
    {
        // Mon 12 Jan – Sun 18 Jan 2026, all CST (UTC-6).
        var (start, end) = ScheduleWindow.ToUtcRange(new DateOnly(2026, 1, 12), new DateOnly(2026, 1, 18), Chicago);

        Assert.Equal(new DateTimeOffset(2026, 1, 12, 6, 0, 0, TimeSpan.Zero), start);
        Assert.Equal(new DateTimeOffset(2026, 1, 19, 6, 0, 0, TimeSpan.Zero), end);
        Assert.Equal(TimeSpan.Zero, start.Offset);
    }

    [Fact]
    public void SpringForwardDay_Is23Hours()
    {
        // DST starts Sun 8 Mar 2026 in the US.
        var (start, end) = ScheduleWindow.ToUtcRange(new DateOnly(2026, 3, 8), new DateOnly(2026, 3, 8), Chicago);

        Assert.Equal(new DateTimeOffset(2026, 3, 8, 6, 0, 0, TimeSpan.Zero), start);
        Assert.Equal(new DateTimeOffset(2026, 3, 9, 5, 0, 0, TimeSpan.Zero), end);
        Assert.Equal(TimeSpan.FromHours(23), end - start);
    }

    [Fact]
    public void FallBackDay_Is25Hours()
    {
        // DST ends Sun 1 Nov 2026 in the US.
        var (start, end) = ScheduleWindow.ToUtcRange(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 1), Chicago);

        Assert.Equal(TimeSpan.FromHours(25), end - start);
    }

    [Fact]
    public void WeekSpanningSpringForward_Is167Hours()
    {
        var (start, end) = ScheduleWindow.ToUtcRange(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 8), Chicago);

        Assert.Equal(TimeSpan.FromHours(7 * 24 - 1), end - start);
    }

    [Fact]
    public void MidnightThatDoesNotExist_StartsAtFirstValidLocalTime()
    {
        // Cuba springs forward at 00:00 -> 01:00 (second Sunday in March).
        var havana = TimeZoneInfo.FindSystemTimeZoneById("America/Havana");
        var start = ScheduleWindow.StartOfDayUtc(new DateOnly(2026, 3, 8), havana);

        var local = TimeZoneInfo.ConvertTime(start, havana);
        Assert.Equal(new DateTime(2026, 3, 8, 1, 0, 0), local.DateTime);
    }

    [Fact]
    public void EndBeforeStart_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ScheduleWindow.ToUtcRange(new DateOnly(2026, 1, 2), new DateOnly(2026, 1, 1), Chicago));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Not/A_Zone")]
    public void CompanyTimeZone_MissingOrUnknown_FailsLoudly(string? id)
    {
        Assert.Throws<InvalidTimeZoneException>(() => CompanyTimeZone.From(id));
    }

    [Fact]
    public void CompanyTimeZone_KeepsTheIanaIdentifier()
    {
        var zone = CompanyTimeZone.From("America/Chicago");

        Assert.Equal("America/Chicago", zone.Id);
        Assert.Equal(TimeSpan.FromHours(-6), zone.Zone.GetUtcOffset(new DateTime(2026, 1, 15)));
    }
}
