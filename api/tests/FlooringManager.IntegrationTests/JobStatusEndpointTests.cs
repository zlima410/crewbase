using System.Net;
using System.Net.Http.Json;
using FlooringManager.Application.Jobs;
using FlooringManager.Domain.Jobs;

namespace FlooringManager.IntegrationTests;

public sealed class JobStatusEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string Url(Guid jobId) => $"/api/v1/jobs/{jobId}/status";

    private async Task<HttpResponseMessage> MoveAsync(HttpClient client, Guid jobId, JobStatus status) =>
        await client.PatchAsJsonAsync(Url(jobId), new UpdateJobStatusRequest(status), TestJson.Options);

    [Fact]
    public async Task FieldWorkflow_StartPauseResumeComplete_RecordsActualTimes()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant);
        var client = factory.ClientFor(tenant.Sub);

        var started = await (await MoveAsync(client, jobId, JobStatus.InProgress))
            .Content.ReadFromJsonAsync<JobResponse>(TestJson.Options);
        Assert.Equal(JobStatus.InProgress, started!.Status);
        Assert.NotNull(started.ActualStart);
        Assert.Null(started.ActualEnd);
        Assert.Equal([JobStatus.Waiting, JobStatus.Completed, JobStatus.Cancelled], started.NextStatuses.ToArray());

        await MoveAsync(client, jobId, JobStatus.Waiting);
        var resumed = await (await MoveAsync(client, jobId, JobStatus.InProgress))
            .Content.ReadFromJsonAsync<JobResponse>(TestJson.Options);
        Assert.Equal(started.ActualStart, resumed!.ActualStart);

        var done = await (await MoveAsync(client, jobId, JobStatus.Completed))
            .Content.ReadFromJsonAsync<JobResponse>(TestJson.Options);
        Assert.Equal(JobStatus.Completed, done!.Status);
        Assert.NotNull(done.ActualEnd);
        Assert.Empty(done.NextStatuses);
    }

    [Theory]
    [InlineData(JobStatus.Scheduled, JobStatus.Completed)]
    [InlineData(JobStatus.Scheduled, JobStatus.Waiting)]
    [InlineData(JobStatus.Completed, JobStatus.InProgress)]
    [InlineData(JobStatus.Cancelled, JobStatus.Scheduled)]
    [InlineData(JobStatus.InProgress, JobStatus.Scheduled)]
    public async Task InvalidTransition_Returns409_AndLeavesStatus(JobStatus from, JobStatus to)
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant, from);
        var client = factory.ClientFor(tenant.Sub);

        var response = await MoveAsync(client, jobId, to);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var job = await client.GetFromJsonAsync<JobResponse>($"/api/v1/jobs/{jobId}", TestJson.Options);
        Assert.Equal(from, job!.Status);
    }

    [Fact]
    public async Task SameStatus_IsAHarmlessRetry()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant, JobStatus.InProgress);

        var response = await MoveAsync(factory.ClientFor(tenant.Sub), jobId, JobStatus.InProgress);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task MissingOrUnknownStatus_Returns400()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant);
        var client = factory.ClientFor(tenant.Sub);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PatchAsJsonAsync(Url(jobId), new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PatchAsJsonAsync(Url(jobId), new { status = "Teleported" })).StatusCode);
    }

    [Fact]
    public async Task OtherCompanysJob_Returns404()
    {
        var a = await factory.SeedTenantAsync();
        var b = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(a);

        var response = await MoveAsync(factory.ClientFor(b.Sub), jobId, JobStatus.InProgress);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
