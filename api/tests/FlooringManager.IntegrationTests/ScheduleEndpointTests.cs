using System.Net;
using System.Net.Http.Json;
using FlooringManager.Application.Jobs;
using FlooringManager.Application.Scheduling;
using FlooringManager.Domain.Estimates;
using FlooringManager.Domain.Jobs;
using FlooringManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FlooringManager.IntegrationTests;

/// <summary>
/// Covers setting job dates (Phase 6, Step 18) and reading them back as a schedule
/// (Step 19). Seeded tenants are in America/Chicago, so local midnight is 06:00 UTC
/// in winter and 05:00 UTC in summer.
/// </summary>
public sealed class ScheduleEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static DateTimeOffset Utc(int y, int m, int d, int h = 0, int min = 0) =>
        new(y, m, d, h, min, 0, TimeSpan.Zero);

    private async Task<Guid> SeedJobAsync(
        TestTenant tenant,
        DateTimeOffset? start,
        DateTimeOffset? end = null,
        JobStatus status = JobStatus.Scheduled,
        string? number = null,
        params WorkType[] workTypes)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = DateTimeOffset.UtcNow;
        number ??= $"JOB-{Guid.NewGuid():N}"[..12];

        var estimate = new Estimate
        {
            Id = Guid.NewGuid(),
            CompanyId = tenant.CompanyId,
            CustomerId = tenant.CustomerId,
            PropertyId = tenant.PropertyId,
            EstimateNumber = $"EST-{number}",
            Status = EstimateStatus.Accepted,
            CreatedDate = now,
            UpdatedAt = now
        };
        var job = new Job
        {
            Id = Guid.NewGuid(),
            CompanyId = tenant.CompanyId,
            CustomerId = tenant.CustomerId,
            PropertyId = tenant.PropertyId,
            EstimateId = estimate.Id,
            JobNumber = number,
            Status = status,
            ScheduledStart = start,
            ScheduledEnd = end,
            CreatedAt = now,
            UpdatedAt = now
        };
        for (var i = 0; i < workTypes.Length; i++)
        {
            job.Rooms.Add(new JobRoom
            {
                Id = Guid.NewGuid(),
                JobId = job.Id,
                Name = $"Room {i + 1}",
                SquareFeet = 100,
                BillableSquareFeet = 100,
                WorkType = workTypes[i],
                Position = i
            });
        }

        db.Estimates.Add(estimate);
        db.Jobs.Add(job);
        await db.SaveChangesAsync();
        return job.Id;
    }

    private async Task<ScheduleResponse> GetScheduleAsync(TestTenant tenant, string from, string to)
    {
        var response = await factory.ClientFor(tenant.Sub).GetAsync($"/api/v1/schedule?from={from}&to={to}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ScheduleResponse>(TestJson.Options))!;
    }

    // ---- GET /api/v1/schedule ----

    [Fact]
    public async Task Schedule_WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/schedule?from=2026-01-12&to=2026-01-18");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?from=2026-01-12")]
    [InlineData("?from=2026-01-18&to=2026-01-12")]
    [InlineData("?from=2026-01-01&to=2026-03-01")]
    [InlineData("?from=not-a-date&to=2026-01-12")]
    public async Task Schedule_InvalidRange_Returns400(string query)
    {
        var tenant = await factory.SeedTenantAsync();
        var response = await factory.ClientFor(tenant.Sub).GetAsync($"/api/v1/schedule{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Schedule_ReturnsJobsInsideTheWeek_InStartOrder()
    {
        var tenant = await factory.SeedTenantAsync();
        var tuesday = await SeedJobAsync(tenant, Utc(2026, 1, 13, 14), Utc(2026, 1, 13, 23), number: "JOB-TUE",
            workTypes: [WorkType.Refinishing, WorkType.Refinishing, WorkType.Repair]);
        var monday = await SeedJobAsync(tenant, Utc(2026, 1, 12, 14), number: "JOB-MON");
        await SeedJobAsync(tenant, Utc(2026, 1, 20, 14), number: "JOB-NEXT-WEEK");
        await SeedJobAsync(tenant, Utc(2026, 1, 5, 14), number: "JOB-LAST-WEEK");
        await SeedJobAsync(tenant, null, number: "JOB-UNSCHEDULED");

        var schedule = await GetScheduleAsync(tenant, "2026-01-12", "2026-01-18");

        Assert.Equal("America/Chicago", schedule.TimeZoneId);
        Assert.Equal(new DateOnly(2026, 1, 12), schedule.From);
        Assert.Equal(new[] { monday, tuesday }, schedule.Items.Select(i => i.Id).ToArray());

        var tue = schedule.Items[1];
        Assert.Equal("Sarah Johnson", tue.CustomerName);
        Assert.Contains("123 Oak St", tue.PropertyAddress);
        Assert.Equal(new[] { WorkType.Refinishing, WorkType.Repair }, tue.WorkTypes.ToArray());
        Assert.Empty(schedule.Items[0].WorkTypes);
    }

    [Fact]
    public async Task Schedule_UsesCompanyLocalDayBoundaries()
    {
        var tenant = await factory.SeedTenantAsync();
        // 05:30 UTC Monday is 23:30 Sunday in Chicago: belongs to the previous week.
        await SeedJobAsync(tenant, Utc(2026, 1, 12, 5, 30), number: "JOB-SUN-NIGHT");
        // 05:30 UTC the following Monday is 23:30 Sunday local: last day of this week.
        var lateSunday = await SeedJobAsync(tenant, Utc(2026, 1, 19, 5, 30), number: "JOB-THIS-SUN");

        var schedule = await GetScheduleAsync(tenant, "2026-01-12", "2026-01-18");

        Assert.Equal(new[] { lateSunday }, schedule.Items.Select(i => i.Id).ToArray());
    }

    [Fact]
    public async Task Schedule_IncludesMultiDayJobsThatOverlapTheRange()
    {
        var tenant = await factory.SeedTenantAsync();
        // Starts the previous Thursday, finishes this Tuesday.
        var spanning = await SeedJobAsync(tenant, Utc(2026, 1, 8, 14), Utc(2026, 1, 13, 23));
        // Ends exactly at local midnight starting this week: does not spill into it.
        await SeedJobAsync(tenant, Utc(2026, 1, 9, 14), Utc(2026, 1, 12, 6));

        var schedule = await GetScheduleAsync(tenant, "2026-01-12", "2026-01-18");

        Assert.Equal(new[] { spanning }, schedule.Items.Select(i => i.Id).ToArray());
    }

    [Fact]
    public async Task Schedule_LeavesOutCancelledJobs()
    {
        var tenant = await factory.SeedTenantAsync();
        var done = await SeedJobAsync(tenant, Utc(2026, 1, 13, 14), status: JobStatus.Completed);
        await SeedJobAsync(tenant, Utc(2026, 1, 14, 14), status: JobStatus.Cancelled);

        var schedule = await GetScheduleAsync(tenant, "2026-01-12", "2026-01-18");

        Assert.Equal(new[] { done }, schedule.Items.Select(i => i.Id).ToArray());
    }

    [Fact]
    public async Task Schedule_IsScopedToCompany()
    {
        var a = await factory.SeedTenantAsync();
        var b = await factory.SeedTenantAsync();
        var jobA = await SeedJobAsync(a, Utc(2026, 1, 13, 14));
        await SeedJobAsync(b, Utc(2026, 1, 13, 14));

        var schedule = await GetScheduleAsync(a, "2026-01-12", "2026-01-18");

        Assert.Equal(new[] { jobA }, schedule.Items.Select(i => i.Id).ToArray());
    }

    [Fact]
    public async Task Schedule_SpringForwardWeek_KeepsSundayNightJobs()
    {
        var tenant = await factory.SeedTenantAsync();
        // Sun 8 Mar 2026 23:30 CDT is 04:30 UTC Monday. A fixed 7×24h window from
        // Monday 06:00 UTC would end at 06:00 UTC and wrongly include Monday 00:30 CDT too.
        var sundayNight = await SeedJobAsync(tenant, Utc(2026, 3, 9, 4, 30));
        await SeedJobAsync(tenant, Utc(2026, 3, 9, 5, 30)); // Mon 00:30 CDT: next week.

        var schedule = await GetScheduleAsync(tenant, "2026-03-02", "2026-03-08");

        Assert.Equal(new[] { sundayNight }, schedule.Items.Select(i => i.Id).ToArray());
    }

    [Fact]
    public async Task Schedule_CompanyWithoutTimeZone_Returns500WithoutLeakingDetail()
    {
        var tenant = await factory.SeedTenantAsync(timeZoneId: "");

        var response = await factory.ClientFor(tenant.Sub).GetAsync("/api/v1/schedule?from=2026-01-12&to=2026-01-18");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("TimeZoneId", await response.Content.ReadAsStringAsync());
    }

    // ---- PATCH /api/v1/jobs/{id}/schedule ----

    [Fact]
    public async Task PatchSchedule_SetsDates_AndStoresThemAsUtc()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await SeedJobAsync(tenant, null);
        var client = factory.ClientFor(tenant.Sub);

        var start = new DateTimeOffset(2026, 1, 13, 8, 0, 0, TimeSpan.FromHours(-6));
        var end = new DateTimeOffset(2026, 1, 15, 17, 0, 0, TimeSpan.FromHours(-6));
        var response = await client.PatchAsJsonAsync($"/api/v1/jobs/{jobId}/schedule",
            new UpdateJobScheduleRequest(start, end));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var job = await response.Content.ReadFromJsonAsync<JobResponse>(TestJson.Options);
        Assert.Equal(start, job!.ScheduledStart);
        Assert.Equal(end, job.ScheduledEnd);
        Assert.Equal(TimeSpan.Zero, job.ScheduledStart!.Value.Offset);

        // And the job now appears on the schedule on Tue–Thu of that week.
        var schedule = await GetScheduleAsync(tenant, "2026-01-12", "2026-01-18");
        Assert.Equal(new[] { jobId }, schedule.Items.Select(i => i.Id).ToArray());
    }

    [Fact]
    public async Task PatchSchedule_NullsClearTheSchedule()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await SeedJobAsync(tenant, Utc(2026, 1, 13, 14), Utc(2026, 1, 13, 23));

        var response = await factory.ClientFor(tenant.Sub).PatchAsJsonAsync(
            $"/api/v1/jobs/{jobId}/schedule", new UpdateJobScheduleRequest(null, null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var job = await response.Content.ReadFromJsonAsync<JobResponse>(TestJson.Options);
        Assert.Null(job!.ScheduledStart);
        Assert.Null(job.ScheduledEnd);
    }

    [Fact]
    public async Task PatchSchedule_EndBeforeStart_Returns400_AndChangesNothing()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await SeedJobAsync(tenant, null);

        var response = await factory.ClientFor(tenant.Sub).PatchAsJsonAsync(
            $"/api/v1/jobs/{jobId}/schedule",
            new UpdateJobScheduleRequest(Utc(2026, 1, 14), Utc(2026, 1, 13)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var job = await db.Jobs.AsNoTracking().SingleAsync(j => j.Id == jobId);
        Assert.Null(job.ScheduledStart);
    }

    [Fact]
    public async Task PatchSchedule_JobInAnotherCompany_Returns404()
    {
        var a = await factory.SeedTenantAsync();
        var b = await factory.SeedTenantAsync();
        var jobId = await SeedJobAsync(a, null);

        var response = await factory.ClientFor(b.Sub).PatchAsJsonAsync(
            $"/api/v1/jobs/{jobId}/schedule", new UpdateJobScheduleRequest(Utc(2026, 1, 13), null));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PatchSchedule_BumpsUpdatedAt_AndKeepsNotes()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await SeedJobAsync(tenant, null);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var seeded = await db.Jobs.SingleAsync(j => j.Id == jobId);
            seeded.InternalNotes = "Bring the edger";
            seeded.UpdatedAt = Utc(2020, 1, 1);
            await db.SaveChangesAsync();
        }

        var response = await factory.ClientFor(tenant.Sub).PatchAsJsonAsync(
            $"/api/v1/jobs/{jobId}/schedule", new UpdateJobScheduleRequest(Utc(2026, 1, 13, 14), null));

        var job = await response.Content.ReadFromJsonAsync<JobResponse>(TestJson.Options);
        Assert.Equal("Bring the edger", job!.InternalNotes);
        Assert.True(job.UpdatedAt > Utc(2020, 1, 1));
    }

    // ---- PUT /api/v1/jobs/{id} ----

    [Fact]
    public async Task Put_ReplacesDatesAndNotes()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await SeedJobAsync(tenant, null);

        var response = await factory.ClientFor(tenant.Sub).PutAsJsonAsync($"/api/v1/jobs/{jobId}",
            new UpdateJobRequest(Utc(2026, 1, 13, 14), Utc(2026, 1, 14, 23), "  Sand and refinish  ", null, "Pets inside"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var job = await response.Content.ReadFromJsonAsync<JobResponse>(TestJson.Options);
        Assert.Equal(Utc(2026, 1, 13, 14), job!.ScheduledStart);
        Assert.Equal("Sand and refinish", job.Description);
        Assert.Null(job.InternalNotes);
        Assert.Equal("Pets inside", job.CustomerNotes);
    }

    [Fact]
    public async Task Put_EndBeforeStart_Returns400()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await SeedJobAsync(tenant, null);

        var response = await factory.ClientFor(tenant.Sub).PutAsJsonAsync($"/api/v1/jobs/{jobId}",
            new UpdateJobRequest(Utc(2026, 1, 14), Utc(2026, 1, 13), null, null, null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- GET /api/v1/me ----

    private sealed record MeWithZone(Guid CompanyId, string? TimeZoneId);

    [Theory]
    [InlineData("America/Chicago", "America/Chicago")]
    [InlineData("", null)]
    public async Task Me_ReturnsCompanyTimeZone(string stored, string? expected)
    {
        var tenant = await factory.SeedTenantAsync(timeZoneId: stored);

        var me = await factory.ClientFor(tenant.Sub).GetFromJsonAsync<MeWithZone>("/api/v1/me", TestJson.Options);

        Assert.Equal(tenant.CompanyId, me!.CompanyId);
        Assert.Equal(expected, me.TimeZoneId);
    }
}
