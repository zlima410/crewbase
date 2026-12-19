using System.Net;
using System.Net.Http.Json;
using FlooringManager.Application.Photos;
using FlooringManager.Domain.Jobs;
using FlooringManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FlooringManager.IntegrationTests;

public sealed class JobPhotosEndpointTests(PhotoApiFactory factory) : IClassFixture<PhotoApiFactory>
{
    private static string Url(Guid jobId) => $"/api/v1/jobs/{jobId}/photos";

    private static CreateJobPhotoRequest Jpeg(long size = 1_500_000, PhotoCategory category = PhotoCategory.Before) =>
        new("image/jpeg", size, category, "Living room before sanding");

    private async Task<JobPhoto> RowAsync(Guid photoId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.JobPhotos.AsNoTracking().SingleAsync(p => p.Id == photoId);
    }

    private async Task<(TestTenant tenant, Guid jobId, HttpClient client)> SetupAsync()
    {
        var tenant = await factory.SeedTenantAsync();
        var jobId = await factory.SeedJobAsync(tenant);
        return (tenant, jobId, factory.ClientFor(tenant.Sub));
    }

    [Fact]
    public async Task FullFlow_StartUploadComplete_ThenListed()
    {
        var (tenant, jobId, client) = await SetupAsync();

        var start = await client.PostAsJsonAsync(Url(jobId), Jpeg(), TestJson.Options);
        Assert.Equal(HttpStatusCode.Created, start.StatusCode);
        var upload = await start.Content.ReadFromJsonAsync<CreateJobPhotoResponse>(TestJson.Options);

        var row = await RowAsync(upload!.PhotoId);
        Assert.Equal(PhotoStatus.Pending, row.Status);
        Assert.Equal($"company/{tenant.CompanyId}/job/{jobId}/{upload.PhotoId}.jpg", row.StoragePath);
        Assert.Contains(row.StoragePath, upload.UploadUrl.ToString());

        // Pending photos are not listed.
        var before = await client.GetFromJsonAsync<List<JobPhotoResponse>>(Url(jobId), TestJson.Options);
        Assert.Empty(before!);

        factory.Storage.Put(row.StoragePath, 1_500_000, "image/jpeg");
        var complete = await client.PostAsync($"{Url(jobId)}/{upload.PhotoId}/complete", null);
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);

        var photos = await client.GetFromJsonAsync<List<JobPhotoResponse>>(Url(jobId), TestJson.Options);
        var photo = Assert.Single(photos!);
        Assert.Equal(PhotoCategory.Before, photo.Category);
        Assert.Equal("Living room before sanding", photo.Caption);
        Assert.Equal("Test User", photo.UploadedByName);
        Assert.NotNull(photo.Url);
    }

    [Fact]
    public async Task Complete_IsIdempotent()
    {
        var (_, jobId, client) = await SetupAsync();
        var upload = await (await client.PostAsJsonAsync(Url(jobId), Jpeg(), TestJson.Options))
            .Content.ReadFromJsonAsync<CreateJobPhotoResponse>(TestJson.Options);
        factory.Storage.Put((await RowAsync(upload!.PhotoId)).StoragePath, 1_500_000, "image/jpeg");

        var first = await client.PostAsync($"{Url(jobId)}/{upload.PhotoId}/complete", null);
        var second = await client.PostAsync($"{Url(jobId)}/{upload.PhotoId}/complete", null);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    }

    [Fact]
    public async Task Complete_BeforeUpload_Returns409_AndStaysPending()
    {
        var (_, jobId, client) = await SetupAsync();
        var upload = await (await client.PostAsJsonAsync(Url(jobId), Jpeg(), TestJson.Options))
            .Content.ReadFromJsonAsync<CreateJobPhotoResponse>(TestJson.Options);

        var response = await client.PostAsync($"{Url(jobId)}/{upload!.PhotoId}/complete", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(PhotoStatus.Pending, (await RowAsync(upload.PhotoId)).Status);
    }

    [Fact]
    public async Task Complete_SizeMismatch_Returns409_AndRemovesObjectAndRow()
    {
        var (_, jobId, client) = await SetupAsync();
        var upload = await (await client.PostAsJsonAsync(Url(jobId), Jpeg(1_000), TestJson.Options))
            .Content.ReadFromJsonAsync<CreateJobPhotoResponse>(TestJson.Options);
        var path = (await RowAsync(upload!.PhotoId)).StoragePath;
        factory.Storage.Put(path, 9_000_000, "image/jpeg");

        var response = await client.PostAsync($"{Url(jobId)}/{upload.PhotoId}/complete", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.False(factory.Storage.Has(path));
        using var scope = factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .JobPhotos.AnyAsync(p => p.Id == upload.PhotoId));
    }

    [Theory]
    [InlineData("image/gif", 1000)]
    [InlineData("application/pdf", 1000)]
    [InlineData("image/jpeg", 0)]
    [InlineData("image/jpeg", 10 * 1024 * 1024 + 1)]
    public async Task Start_RejectsDisallowedTypeOrSize(string contentType, long size)
    {
        var (_, jobId, client) = await SetupAsync();

        var response = await client.PostAsJsonAsync(Url(jobId),
            new CreateJobPhotoRequest(contentType, size, PhotoCategory.Other, null), TestJson.Options);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Start_WithoutCategory_Returns400()
    {
        var (_, jobId, client) = await SetupAsync();

        var response = await client.PostAsJsonAsync(Url(jobId), new { contentType = "image/png", byteSize = 1000 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OtherCompany_CannotStartCompleteOrList()
    {
        var (_, jobId, client) = await SetupAsync();
        var upload = await (await client.PostAsJsonAsync(Url(jobId), Jpeg(), TestJson.Options))
            .Content.ReadFromJsonAsync<CreateJobPhotoResponse>(TestJson.Options);

        var other = factory.ClientFor((await factory.SeedTenantAsync()).Sub);

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(Url(jobId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(Url(jobId), Jpeg(), TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.PostAsync($"{Url(jobId)}/{upload!.PhotoId}/complete", null)).StatusCode);
    }

    [Fact]
    public async Task Complete_PhotoFromAnotherJob_Returns404()
    {
        var (tenant, jobA, client) = await SetupAsync();
        var jobB = await factory.SeedJobAsync(tenant);
        var upload = await (await client.PostAsJsonAsync(Url(jobA), Jpeg(), TestJson.Options))
            .Content.ReadFromJsonAsync<CreateJobPhotoResponse>(TestJson.Options);

        var response = await client.PostAsync($"{Url(jobB)}/{upload!.PhotoId}/complete", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Sweep_RemovesOnlyStalePending()
    {
        var (_, jobId, client) = await SetupAsync();
        var stale = await (await client.PostAsJsonAsync(Url(jobId), Jpeg(), TestJson.Options))
            .Content.ReadFromJsonAsync<CreateJobPhotoResponse>(TestJson.Options);
        var fresh = await (await client.PostAsJsonAsync(Url(jobId), Jpeg(), TestJson.Options))
            .Content.ReadFromJsonAsync<CreateJobPhotoResponse>(TestJson.Options);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var row = await db.JobPhotos.SingleAsync(p => p.Id == stale!.PhotoId);
        row.CreatedAt = DateTimeOffset.UtcNow.AddHours(-25);
        await db.SaveChangesAsync();

        var removed = await scope.ServiceProvider.GetRequiredService<IJobPhotoService>().SweepStalePendingAsync(default);

        Assert.True(removed >= 1);
        Assert.Contains(row.StoragePath, factory.Storage.Deleted);
        Assert.False(await db.JobPhotos.AnyAsync(p => p.Id == stale!.PhotoId));
        Assert.True(await db.JobPhotos.AnyAsync(p => p.Id == fresh!.PhotoId));
    }

    [Fact]
    public async Task StorageNotConfigured_Returns503()
    {
        var (_, jobId, client) = await SetupAsync();
        factory.Storage.IsConfigured = false;
        try
        {
            var response = await client.PostAsJsonAsync(Url(jobId), Jpeg(), TestJson.Options);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
        finally
        {
            factory.Storage.IsConfigured = true;
        }
    }
}
