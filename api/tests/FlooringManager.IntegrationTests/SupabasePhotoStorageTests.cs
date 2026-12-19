using System.Net;
using System.Text;
using FlooringManager.Infrastructure.Photos;
using Microsoft.Extensions.Options;

namespace FlooringManager.IntegrationTests;

/// <summary>
/// Checks the HTTP calls made to Supabase Storage without a real project: routes,
/// auth headers, and how responses are read.
/// </summary>
public sealed class SupabasePhotoStorageTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string? Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            Calls.Add((request, body));
            return respond(request);
        }
    }

    private static (SupabasePhotoStorage storage, StubHandler handler) Create(
        Func<HttpRequestMessage, HttpResponseMessage> respond, string key = "sb_secret_abc")
    {
        var handler = new StubHandler(respond);
        var options = Options.Create(new SupabaseStorageOptions
        {
            Url = "https://abcd.supabase.co/",
            ServiceKey = key,
            Bucket = "job-photos"
        });
        return (new SupabasePhotoStorage(new HttpClient(handler), options), handler);
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task SignedUpload_PostsToSignRoute_AndBuildsAbsoluteUrl()
    {
        var (storage, handler) = Create(_ =>
            Json("""{"url":"/object/upload/sign/job-photos/company/c/job/j/p.jpg?token=abc"}"""));

        var url = await storage.CreateSignedUploadUrlAsync("company/c/job/j/p.jpg", default);

        var (request, _) = Assert.Single(handler.Calls);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://abcd.supabase.co/storage/v1/object/upload/sign/job-photos/company/c/job/j/p.jpg",
            request.RequestUri!.ToString());
        Assert.Equal("sb_secret_abc", request.Headers.GetValues("apikey").Single());
        Assert.Null(request.Headers.Authorization);
        Assert.Equal(
            "https://abcd.supabase.co/storage/v1/object/upload/sign/job-photos/company/c/job/j/p.jpg?token=abc",
            url.ToString());
    }

    [Fact]
    public async Task LegacyJwtKey_IsAlsoSentAsBearer()
    {
        var (storage, handler) = Create(_ => Json("""{"url":"/x?token=t"}"""), key: "eyJhbGciOi.payload.sig");

        await storage.CreateSignedUploadUrlAsync("p.jpg", default);

        Assert.Equal("Bearer", handler.Calls[0].Request.Headers.Authorization!.Scheme);
    }

    [Fact]
    public async Task Info_ReadsSizeAndType()
    {
        var (storage, handler) = Create(_ =>
            Json("""{"id":"1","name":"p.jpg","size":12345,"content_type":"image/jpeg"}"""));

        var info = await storage.GetInfoAsync("company/c/p.jpg", default);

        Assert.Equal("https://abcd.supabase.co/storage/v1/object/info/job-photos/company/c/p.jpg",
            handler.Calls[0].Request.RequestUri!.ToString());
        Assert.Equal(12345, info!.Size);
        Assert.Equal("image/jpeg", info.ContentType);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, """{"error":"not_found"}""")]
    [InlineData(HttpStatusCode.BadRequest, """{"statusCode":"404","error":"not_found","message":"Object not found"}""")]
    public async Task Info_MissingObject_ReturnsNull(HttpStatusCode status, string body)
    {
        var (storage, _) = Create(_ => Json(body, status));

        Assert.Null(await storage.GetInfoAsync("missing.jpg", default));
    }

    [Fact]
    public async Task Info_OtherFailure_Throws()
    {
        var (storage, _) = Create(_ => Json("""{"error":"InvalidJWT"}""", HttpStatusCode.Unauthorized));

        await Assert.ThrowsAsync<HttpRequestException>(() => storage.GetInfoAsync("p.jpg", default));
    }

    [Fact]
    public async Task SignedDownloads_BatchSign_SkipsErrors()
    {
        var (storage, handler) = Create(_ => Json("""
            [{"path":"a.jpg","signedURL":"/object/sign/job-photos/a.jpg?token=1","error":null},
             {"path":"b.jpg","signedURL":null,"error":"Either the object does not exist or you do not have access to it"}]
            """));

        var urls = await storage.CreateSignedDownloadUrlsAsync(["a.jpg", "b.jpg"], TimeSpan.FromHours(1), default);

        var (request, body) = Assert.Single(handler.Calls);
        Assert.Equal("https://abcd.supabase.co/storage/v1/object/sign/job-photos", request.RequestUri!.ToString());
        Assert.Contains("\"expiresIn\":3600", body);
        Assert.Equal("https://abcd.supabase.co/storage/v1/object/sign/job-photos/a.jpg?token=1", urls["a.jpg"].ToString());
        Assert.False(urls.ContainsKey("b.jpg"));
    }

    [Fact]
    public async Task Delete_SendsPrefixes()
    {
        var (storage, handler) = Create(_ => Json("[]"));

        await storage.DeleteAsync(["a.jpg", "b.jpg"], default);

        var (request, body) = Assert.Single(handler.Calls);
        Assert.Equal(HttpMethod.Delete, request.Method);
        Assert.Equal("https://abcd.supabase.co/storage/v1/object/job-photos", request.RequestUri!.ToString());
        Assert.Contains("\"prefixes\":[\"a.jpg\",\"b.jpg\"]", body);
    }

    [Fact]
    public void Unconfigured_ReportsSo()
    {
        var storage = new SupabasePhotoStorage(new HttpClient(), Options.Create(new SupabaseStorageOptions()));
        Assert.False(storage.IsConfigured);
    }
}
