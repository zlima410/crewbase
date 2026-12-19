using System.Net;
using System.Net.Http.Json;
using FlooringManager.Application.Customers;
using FlooringManager.Application.Estimates;
using FlooringManager.Application.Invoices;
using FlooringManager.Application.Jobs;
using FlooringManager.Application.Scheduling;
using FlooringManager.Domain.Estimates;
using FlooringManager.Domain.Invoices;
using FlooringManager.Domain.Jobs;

namespace FlooringManager.IntegrationTests;

/// <summary>
/// Behaviour that only the real database engine can confirm: that the migrations
/// apply, that search is genuinely case-insensitive, and that number allocation holds
/// up under concurrent writers.
/// </summary>
[Trait("Category", "Postgres")]
public sealed class PostgresBehaviourTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task Migrations_Apply_AndTheApiIsHealthy()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task JobSchedule_AcceptsOffsetInstants_AndAppearsOnTheSchedule()
    {
        // timestamptz rejects a DateTimeOffset with a non-zero offset, so this fails
        // unless the API normalizes to UTC before saving.
        var tenant = await factory.SeedTenantAsync();
        var client = factory.ClientFor(tenant.Sub);

        var created = await client.PostAsJsonAsync("/api/v1/estimates", Request(tenant));
        var estimate = await created.Content.ReadFromJsonAsync<EstimateResponse>(TestJson.Options);
        await client.PostAsync($"/api/v1/estimates/{estimate!.Id}/send", null);
        var accepted = await client.PostAsync($"/api/v1/estimates/{estimate.Id}/accept", null);
        var job = await accepted.Content.ReadFromJsonAsync<JobResponse>(TestJson.Options);

        var start = new DateTimeOffset(2026, 3, 8, 23, 30, 0, TimeSpan.FromHours(-5)); // Sun night CDT
        var patched = await client.PatchAsJsonAsync(
            $"/api/v1/jobs/{job!.Id}/schedule", new UpdateJobScheduleRequest(start, null));
        Assert.Equal(HttpStatusCode.OK, patched.StatusCode);

        var schedule = await client.GetFromJsonAsync<ScheduleResponse>(
            "/api/v1/schedule?from=2026-03-02&to=2026-03-08", TestJson.Options);
        var item = Assert.Single(schedule!.Items);
        Assert.Equal(job.Id, item.Id);
        Assert.Equal(start, item.ScheduledStart);

        var nextWeek = await client.GetFromJsonAsync<ScheduleResponse>(
            "/api/v1/schedule?from=2026-03-09&to=2026-03-15", TestJson.Options);
        Assert.Empty(nextWeek!.Items);
    }

    [Fact]
    public async Task CustomerSearch_IsCaseInsensitive_OnPostgres()
    {
        var tenant = await factory.SeedTenantAsync();
        var client = factory.ClientFor(tenant.Sub);

        var response = await client.GetAsync("/api/v1/customers?search=JOHNSON");
        var body = await response.Content.ReadFromJsonAsync<CustomerListResponse>(TestJson.Options);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(body!.Items, customer => customer.Id == tenant.CustomerId);
    }

    [Fact]
    public async Task EstimateNumbers_AreSequentialPerCompany()
    {
        var tenant = await factory.SeedTenantAsync();
        var client = factory.ClientFor(tenant.Sub);

        var numbers = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            var response = await client.PostAsJsonAsync("/api/v1/estimates", Request(tenant));
            var body = await response.Content.ReadFromJsonAsync<EstimateResponse>(TestJson.Options);
            numbers.Add(body!.EstimateNumber);
        }

        Assert.Equal(["EST-0001", "EST-0002", "EST-0003"], numbers);
    }

    [Fact]
    public async Task ConcurrentEstimateCreates_ProduceDistinctGapFreeNumbers()
    {
        var tenant = await factory.SeedTenantAsync();
        const int concurrency = 12;

        var responses = await Task.WhenAll(Enumerable.Range(0, concurrency).Select(async _ =>
        {
            var response = await factory.ClientFor(tenant.Sub)
                .PostAsJsonAsync("/api/v1/estimates", Request(tenant));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            return await response.Content.ReadFromJsonAsync<EstimateResponse>(TestJson.Options);
        }));

        var numbers = responses.Select(r => r!.EstimateNumber).OrderBy(n => n).ToArray();

        Assert.Equal(concurrency, numbers.Distinct().Count());
        Assert.Equal(
            Enumerable.Range(1, concurrency).Select(i => $"EST-{i:D4}"),
            numbers);
    }

    [Fact]
    public async Task EstimateNumbering_IsIndependentPerCompany()
    {
        var first = await factory.SeedTenantAsync();
        var second = await factory.SeedTenantAsync();

        foreach (var tenant in new[] { first, second })
        {
            var response = await factory.ClientFor(tenant.Sub)
                .PostAsJsonAsync("/api/v1/estimates", Request(tenant));
            var body = await response.Content.ReadFromJsonAsync<EstimateResponse>(TestJson.Options);

            Assert.Equal("EST-0001", body!.EstimateNumber);
        }
    }

    [Fact]
    public async Task ConcurrentAccepts_CreateASingleJob()
    {
        var tenant = await factory.SeedTenantAsync();
        var client = factory.ClientFor(tenant.Sub);

        var created = await client.PostAsJsonAsync("/api/v1/estimates", Request(tenant));
        var estimate = await created.Content.ReadFromJsonAsync<EstimateResponse>(TestJson.Options);
        var sent = await client.PostAsync($"/api/v1/estimates/{estimate!.Id}/send", null);
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);

        const int concurrency = 8;
        var responses = await Task.WhenAll(Enumerable.Range(0, concurrency).Select(_ =>
            factory.ClientFor(tenant.Sub)
                .PostAsync($"/api/v1/estimates/{estimate.Id}/accept", null)));

        Assert.All(responses, response =>
            Assert.True(
                response.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK,
                $"Unexpected status {response.StatusCode}"));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));

        var jobs = await Task.WhenAll(responses.Select(r =>
            r.Content.ReadFromJsonAsync<JobResponse>(TestJson.Options)));
        Assert.Single(jobs.Select(j => j!.Id).Distinct());
        Assert.Equal("JOB-0001", jobs[0]!.JobNumber);
    }

    [Fact]
    public async Task ConcurrentInvoiceCreates_ProduceASingleInvoice_AndOverdueFilterWorks()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant, JobStatus.Completed);
        var request = new CreateInvoiceRequest(250m, new DateOnly(2020, 1, 1), null);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            factory.ClientFor(tenant.Sub).PostAsJsonAsync($"/api/v1/jobs/{jobId}/invoice", request, TestJson.Options)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.All(responses, r => Assert.True(
            r.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict, $"Unexpected status {r.StatusCode}"));

        var client = factory.ClientFor(tenant.Sub);
        var invoice = await client.GetFromJsonAsync<InvoiceResponse>($"/api/v1/jobs/{jobId}/invoice", TestJson.Options);
        Assert.Equal("INV-0001", invoice!.InvoiceNumber);

        await client.PatchAsJsonAsync($"/api/v1/invoices/{invoice.Id}/status",
            new UpdateInvoiceStatusRequest(InvoiceStatus.Sent, null, null), TestJson.Options);
        var overdue = await client.GetFromJsonAsync<InvoiceListResponse>(
            "/api/v1/invoices?filter=Overdue&search=inv-0001", TestJson.Options);
        Assert.Single(overdue!.Items);
        Assert.Equal(250m, overdue.Summary.OverdueBalance);
    }

    private static CreateEstimateRequest Request(TestTenant tenant) =>
        new(
            tenant.CustomerId,
            tenant.PropertyId,
            null,
            0m,
            null,
            [
                new EstimateRoomInput(
                    null, "Living Room", 10m, 10m, 0m,
                    FlooringType.SolidHardwood, WorkType.NewInstallation, 3m, 1m)
            ]);
}
