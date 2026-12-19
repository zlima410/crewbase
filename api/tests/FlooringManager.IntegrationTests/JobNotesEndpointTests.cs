using System.Net;
using System.Net.Http.Json;
using FlooringManager.Application.Jobs;

namespace FlooringManager.IntegrationTests;

public sealed class JobNotesEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string Url(Guid jobId) => $"/api/v1/jobs/{jobId}/notes";

    [Fact]
    public async Task Post_AppendsNote_AsTheCaller()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant);

        var response = await factory.ClientFor(tenant.Sub)
            .PostAsJsonAsync(Url(jobId), new CreateJobNoteRequest("  Subfloor is soft by the back door.  "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var note = await response.Content.ReadFromJsonAsync<JobNoteResponse>(TestJson.Options);
        Assert.Equal("Subfloor is soft by the back door.", note!.Text);
        Assert.Equal("Test User", note.AuthorName);
        Assert.Equal(jobId, note.JobId);
    }

    [Fact]
    public async Task Get_ReturnsNotesOldestFirst_AndNeverOverwrites()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant);
        var client = factory.ClientFor(tenant.Sub);

        await client.PostAsJsonAsync(Url(jobId), new CreateJobNoteRequest("Sanded living room."));
        await client.PostAsJsonAsync(Url(jobId), new CreateJobNoteRequest("First coat down."));

        var notes = await client.GetFromJsonAsync<List<JobNoteResponse>>(Url(jobId), TestJson.Options);

        Assert.Equal(["Sanded living room.", "First coat down."], notes!.Select(n => n.Text).ToArray());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Post_BlankText_Returns400(string text)
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant);

        var response = await factory.ClientFor(tenant.Sub).PostAsJsonAsync(Url(jobId), new CreateJobNoteRequest(text));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Post_TooLong_Returns400()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant);

        var response = await factory.ClientFor(tenant.Sub)
            .PostAsJsonAsync(Url(jobId), new CreateJobNoteRequest(new string('x', 2001)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OtherCompanysJob_Returns404_ForReadAndWrite()
    {
        var a = await factory.SeedTenantAsync();
        var b = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(a);
        await factory.ClientFor(a.Sub).PostAsJsonAsync(Url(jobId), new CreateJobNoteRequest("Private"));

        var client = factory.ClientFor(b.Sub);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Url(jobId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync(Url(jobId), new CreateJobNoteRequest("Nope"))).StatusCode);
    }

    [Fact]
    public async Task NoEditOrDeleteRoutes()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant);
        var client = factory.ClientFor(tenant.Sub);
        var created = await (await client.PostAsJsonAsync(Url(jobId), new CreateJobNoteRequest("Keep me")))
            .Content.ReadFromJsonAsync<JobNoteResponse>(TestJson.Options);

        var put = await client.PutAsJsonAsync($"{Url(jobId)}/{created!.Id}", new CreateJobNoteRequest("Changed"));
        var delete = await client.DeleteAsync($"{Url(jobId)}/{created.Id}");

        Assert.True(put.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
        Assert.True(delete.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync(Url(Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
