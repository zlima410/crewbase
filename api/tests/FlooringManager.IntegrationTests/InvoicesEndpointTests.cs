using System.Net;
using System.Net.Http.Json;
using FlooringManager.Application.Invoices;
using FlooringManager.Domain.Invoices;
using FlooringManager.Domain.Jobs;

namespace FlooringManager.IntegrationTests;

public sealed class InvoicesEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string CreateUrl(Guid jobId) => $"/api/v1/jobs/{jobId}/invoice";
    private static string StatusUrl(Guid id) => $"/api/v1/invoices/{id}/status";

    private static async Task<InvoiceResponse> ReadAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<InvoiceResponse>(TestJson.Options))!;

    private async Task<(TestTenant Tenant, HttpClient Client, InvoiceResponse Invoice)> SeedInvoiceAsync(
        CreateInvoiceRequest? request = null)
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant, JobStatus.Completed);
        var client = factory.ClientFor(tenant.Sub);
        var response = await client.PostAsJsonAsync(
            CreateUrl(jobId), request ?? new CreateInvoiceRequest(null, null, null), TestJson.Options);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (tenant, client, await ReadAsync(response));
    }

    private static Task<HttpResponseMessage> MoveAsync(
        HttpClient client, Guid id, InvoiceStatus status, decimal? amountPaid = null, DateOnly? paidDate = null) =>
        client.PatchAsJsonAsync(StatusUrl(id), new UpdateInvoiceStatusRequest(status, amountPaid, paidDate), TestJson.Options);

    [Fact]
    public async Task Create_FromCompletedJob_DefaultsToEstimateTotalAndThirtyDayTerms()
    {
        var (_, client, invoice) = await SeedInvoiceAsync();

        Assert.Equal("INV-0001", invoice.InvoiceNumber);
        Assert.Equal(InvoiceStatus.Draft, invoice.Status);
        Assert.Equal(4850m, invoice.Amount);
        Assert.Equal(4850m, invoice.BalanceDue);
        Assert.Equal("Sarah Johnson", invoice.CustomerName);
        Assert.Equal("123 Oak St, Springfield, IL 62704", invoice.PropertyAddress);
        Assert.False(invoice.IsOverdue);

        var chicagoToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(
            DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Chicago")).DateTime);
        Assert.Equal(chicagoToday.AddDays(30), invoice.DueDate);

        var byJob = await client.GetFromJsonAsync<InvoiceResponse>(CreateUrl(invoice.JobId), TestJson.Options);
        Assert.Equal(invoice.Id, byJob!.Id);
    }

    [Fact]
    public async Task Create_UsesGivenAmountDueDateAndNotes_AndNumbersPerCompany()
    {
        var due = new DateOnly(2027, 1, 15);
        var (tenant, client, first) = await SeedInvoiceAsync(new CreateInvoiceRequest(1234.567m, due, "  Net 30  "));

        Assert.Equal(1234.57m, first.Amount);
        Assert.Equal(due, first.DueDate);
        Assert.Equal("Net 30", first.Notes);

        var secondJob = await factory.SeedJobAsync(tenant, JobStatus.Completed);
        var second = await ReadAsync(await client.PostAsJsonAsync(
            CreateUrl(secondJob), new CreateInvoiceRequest(null, null, null), TestJson.Options));
        Assert.Equal("INV-0002", second.InvoiceNumber);
    }

    [Theory]
    [InlineData(JobStatus.Scheduled)]
    [InlineData(JobStatus.InProgress)]
    [InlineData(JobStatus.Cancelled)]
    public async Task Create_ForJobThatIsNotCompleted_Returns409(JobStatus status)
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant, status);

        var response = await factory.ClientFor(tenant.Sub)
            .PostAsJsonAsync(CreateUrl(jobId), new CreateInvoiceRequest(null, null, null), TestJson.Options);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Create_Twice_Returns409_AndKeepsOneInvoice()
    {
        var (_, client, invoice) = await SeedInvoiceAsync();

        var again = await client.PostAsJsonAsync(
            CreateUrl(invoice.JobId), new CreateInvoiceRequest(null, null, null), TestJson.Options);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var list = await client.GetFromJsonAsync<InvoiceListResponse>("/api/v1/invoices", TestJson.Options);
        Assert.Single(list!.Items);
    }

    [Fact]
    public async Task Create_NegativeAmount_Returns400()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant, JobStatus.Completed);

        var response = await factory.ClientFor(tenant.Sub)
            .PostAsJsonAsync(CreateUrl(jobId), new CreateInvoiceRequest(-1m, null, null), TestJson.Options);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OtherCompany_CannotSeeOrChangeInvoice()
    {
        var (_, _, invoice) = await SeedInvoiceAsync();
        var other = factory.ClientFor((await factory.SeedTenantAsync()).Sub);

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/invoices/{invoice.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(CreateUrl(invoice.JobId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await MoveAsync(other, invoice.Id, InvoiceStatus.Paid)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(
            CreateUrl(invoice.JobId), new CreateInvoiceRequest(null, null, null), TestJson.Options)).StatusCode);

        var list = await other.GetFromJsonAsync<InvoiceListResponse>("/api/v1/invoices", TestJson.Options);
        Assert.Empty(list!.Items);
    }

    [Fact]
    public async Task Workflow_SentThenPartialPaymentsThenPaid_TracksBalance()
    {
        var (_, client, invoice) = await SeedInvoiceAsync(new CreateInvoiceRequest(1000m, null, null));

        var sent = await ReadAsync(await MoveAsync(client, invoice.Id, InvoiceStatus.Sent));
        Assert.Equal(InvoiceStatus.Sent, sent.Status);
        Assert.NotNull(sent.SentAt);

        var part = await ReadAsync(await MoveAsync(client, invoice.Id, InvoiceStatus.PartiallyPaid, 400m));
        Assert.Equal(400m, part.AmountPaid);
        Assert.Equal(600m, part.BalanceDue);

        var more = await ReadAsync(await MoveAsync(client, invoice.Id, InvoiceStatus.PartiallyPaid, 700m));
        Assert.Equal(300m, more.BalanceDue);
        Assert.Equal(sent.SentAt, more.SentAt);

        var paidOn = new DateOnly(2026, 12, 1);
        var paid = await ReadAsync(await MoveAsync(client, invoice.Id, InvoiceStatus.Paid, paidDate: paidOn));
        Assert.Equal(InvoiceStatus.Paid, paid.Status);
        Assert.Equal(1000m, paid.AmountPaid);
        Assert.Equal(0m, paid.BalanceDue);
        Assert.Equal(paidOn, paid.PaidDate);
        Assert.Empty(paid.NextStatuses);
    }

    [Fact]
    public async Task Draft_CanBePaidOnTheSpot()
    {
        var (_, client, invoice) = await SeedInvoiceAsync();

        var paid = await ReadAsync(await MoveAsync(client, invoice.Id, InvoiceStatus.Paid));

        Assert.Equal(InvoiceStatus.Paid, paid.Status);
        Assert.NotNull(paid.PaidDate);
        Assert.Null(paid.SentAt);
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(1500)]
    public async Task PartialPayment_OfFullAmountOrMore_Returns400(int amountPaid)
    {
        var (_, client, invoice) = await SeedInvoiceAsync(new CreateInvoiceRequest(1000m, null, null));

        var response = await MoveAsync(client, invoice.Id, InvoiceStatus.PartiallyPaid, amountPaid);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PartialPayment_WithoutAmount_Returns400()
    {
        var (_, client, invoice) = await SeedInvoiceAsync();

        var response = await MoveAsync(client, invoice.Id, InvoiceStatus.PartiallyPaid);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PartialPayment_CannotGoDown()
    {
        var (_, client, invoice) = await SeedInvoiceAsync(new CreateInvoiceRequest(1000m, null, null));
        await MoveAsync(client, invoice.Id, InvoiceStatus.PartiallyPaid, 500m);

        var response = await MoveAsync(client, invoice.Id, InvoiceStatus.PartiallyPaid, 200m);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(InvoiceStatus.Paid, InvoiceStatus.Sent)]
    [InlineData(InvoiceStatus.Paid, InvoiceStatus.Void)]
    [InlineData(InvoiceStatus.Void, InvoiceStatus.Paid)]
    [InlineData(InvoiceStatus.Sent, InvoiceStatus.Draft)]
    public async Task InvalidTransition_Returns409(InvoiceStatus first, InvoiceStatus then)
    {
        var (_, client, invoice) = await SeedInvoiceAsync();
        Assert.Equal(HttpStatusCode.OK, (await MoveAsync(client, invoice.Id, first)).StatusCode);

        var response = await MoveAsync(client, invoice.Id, then);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task SameStatus_IsAHarmlessRetry()
    {
        var (_, client, invoice) = await SeedInvoiceAsync();
        await MoveAsync(client, invoice.Id, InvoiceStatus.Sent);

        Assert.Equal(HttpStatusCode.OK, (await MoveAsync(client, invoice.Id, InvoiceStatus.Sent)).StatusCode);
    }

    [Fact]
    public async Task Update_EditsUnsettledInvoice_AndRefusesSettledOne()
    {
        var (_, client, invoice) = await SeedInvoiceAsync();
        var due = new DateOnly(2027, 2, 1);

        var updated = await client.PutAsJsonAsync(
            $"/api/v1/invoices/{invoice.Id}", new UpdateInvoiceRequest(5000m, due, "Added stairs"), TestJson.Options);
        var body = await ReadAsync(updated);
        Assert.Equal(5000m, body.Amount);
        Assert.Equal(due, body.DueDate);
        Assert.Equal("Added stairs", body.Notes);

        await MoveAsync(client, invoice.Id, InvoiceStatus.Void);
        var locked = await client.PutAsJsonAsync(
            $"/api/v1/invoices/{invoice.Id}", new UpdateInvoiceRequest(1m, due, null), TestJson.Options);
        Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
    }

    [Fact]
    public async Task Update_AmountBelowWhatWasPaid_Returns400()
    {
        var (_, client, invoice) = await SeedInvoiceAsync(new CreateInvoiceRequest(1000m, null, null));
        await MoveAsync(client, invoice.Id, InvoiceStatus.PartiallyPaid, 600m);

        var response = await client.PutAsJsonAsync(
            $"/api/v1/invoices/{invoice.Id}", new UpdateInvoiceRequest(500m, invoice.DueDate, null), TestJson.Options);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_FiltersAndSummarizesOutstandingAndOverdue()
    {
        var tenant = await factory.SeedTenantAsync();
        var client = factory.ClientFor(tenant.Sub);

        async Task<InvoiceResponse> Create(decimal amount, DateOnly due, InvoiceStatus? status = null, decimal? paid = null)
        {
            var jobId = await factory.SeedJobAsync(tenant, JobStatus.Completed);
            var invoice = await ReadAsync(await client.PostAsJsonAsync(
                CreateUrl(jobId), new CreateInvoiceRequest(amount, due, null), TestJson.Options));
            return status is null ? invoice : await ReadAsync(await MoveAsync(client, invoice.Id, status.Value, paid));
        }

        var past = new DateOnly(2020, 1, 1);
        var future = new DateOnly(2099, 1, 1);

        await Create(100m, future);                                          // Draft: not outstanding
        var overdue = await Create(200m, past, InvoiceStatus.Sent);          // overdue
        await Create(300m, future, InvoiceStatus.PartiallyPaid, 100m);       // outstanding, 200 due
        await Create(400m, past, InvoiceStatus.Paid);                        // settled

        Assert.True(overdue.IsOverdue);

        var all = await client.GetFromJsonAsync<InvoiceListResponse>("/api/v1/invoices", TestJson.Options);
        Assert.Equal(4, all!.Total);
        Assert.Equal(2, all.Summary.OutstandingCount);
        Assert.Equal(400m, all.Summary.OutstandingBalance);
        Assert.Equal(1, all.Summary.OverdueCount);
        Assert.Equal(200m, all.Summary.OverdueBalance);
        // Settled invoices sort last.
        Assert.Equal(InvoiceStatus.Paid, all.Items[^1].Status);

        var outstanding = await client.GetFromJsonAsync<InvoiceListResponse>(
            "/api/v1/invoices?filter=Outstanding", TestJson.Options);
        Assert.Equal(2, outstanding!.Total);

        var overdueOnly = await client.GetFromJsonAsync<InvoiceListResponse>(
            "/api/v1/invoices?filter=Overdue", TestJson.Options);
        Assert.Equal(overdue.Id, Assert.Single(overdueOnly!.Items).Id);

        var paid = await client.GetFromJsonAsync<InvoiceListResponse>(
            "/api/v1/invoices?status=Paid", TestJson.Options);
        Assert.Equal(InvoiceStatus.Paid, Assert.Single(paid!.Items).Status);

        var search = await client.GetFromJsonAsync<InvoiceListResponse>(
            $"/api/v1/invoices?search={overdue.InvoiceNumber}", TestJson.Options);
        Assert.Equal(overdue.Id, Assert.Single(search!.Items).Id);
    }

    [Fact]
    public async Task Unauthenticated_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/invoices");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
