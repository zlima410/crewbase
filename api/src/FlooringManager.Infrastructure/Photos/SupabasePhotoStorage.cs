using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using FlooringManager.Application.Photos;
using Microsoft.Extensions.Options;

namespace FlooringManager.Infrastructure.Photos;

/// <summary>
/// Talks to the Supabase Storage REST API (/storage/v1) with the server's secret key.
/// The routes mirror what supabase-js's StorageFileApi calls.
/// </summary>
public sealed class SupabasePhotoStorage(HttpClient http, IOptions<SupabaseStorageOptions> options) : IPhotoStorage
{
    private readonly SupabaseStorageOptions _options = options.Value;

    public bool IsConfigured => _options.IsConfigured;

    private string StorageBase => _options.Url.TrimEnd('/') + "/storage/v1";

    public async Task<Uri> CreateSignedUploadUrlAsync(string path, CancellationToken ct)
    {
        using var request = Request(HttpMethod.Post, $"object/upload/sign/{_options.Bucket}/{path}");
        request.Content = JsonContent.Create(new { });

        using var response = await http.SendAsync(request, ct);
        await EnsureSuccessAsync(response, "create a signed upload URL", ct);

        var body = await response.Content.ReadFromJsonAsync<SignedUploadBody>(ct)
            ?? throw new InvalidOperationException("Storage returned an empty signed upload response.");

        return new Uri(StorageBase + body.Url);
    }

    public async Task<StoredObjectInfo?> GetInfoAsync(string path, CancellationToken ct)
    {
        using var request = Request(HttpMethod.Get, $"object/info/{_options.Bucket}/{path}");
        using var response = await http.SendAsync(request, ct);

        // Storage reports a missing key as 404, or as 400 with a "not_found" body.
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var text = await response.Content.ReadAsStringAsync(ct);
            if (text.Contains("not_found", StringComparison.OrdinalIgnoreCase)
                || text.Contains("NoSuchKey", StringComparison.OrdinalIgnoreCase)
                || text.Contains("Object not found", StringComparison.OrdinalIgnoreCase))
                return null;
        }

        await EnsureSuccessAsync(response, "read object info", ct);

        var info = await response.Content.ReadFromJsonAsync<ObjectInfoBody>(ct);
        return info?.Size is { } size ? new StoredObjectInfo(size, info.ContentType) : null;
    }

    public async Task<IReadOnlyDictionary<string, Uri>> CreateSignedDownloadUrlsAsync(
        IReadOnlyCollection<string> paths, TimeSpan expiresIn, CancellationToken ct)
    {
        if (paths.Count == 0) return new Dictionary<string, Uri>();

        using var request = Request(HttpMethod.Post, $"object/sign/{_options.Bucket}");
        request.Content = JsonContent.Create(new { expiresIn = (int)expiresIn.TotalSeconds, paths });

        using var response = await http.SendAsync(request, ct);
        await EnsureSuccessAsync(response, "sign download URLs", ct);

        var items = await response.Content.ReadFromJsonAsync<List<SignedDownloadBody>>(ct) ?? [];

        return items
            .Where(i => i.Path is not null && i.SignedUrl is not null && i.Error is null)
            .ToDictionary(i => i.Path!, i => new Uri(StorageBase + i.SignedUrl));
    }

    public async Task DeleteAsync(IReadOnlyCollection<string> paths, CancellationToken ct)
    {
        if (paths.Count == 0) return;

        using var request = Request(HttpMethod.Delete, $"object/{_options.Bucket}");
        request.Content = JsonContent.Create(new { prefixes = paths });

        using var response = await http.SendAsync(request, ct);
        await EnsureSuccessAsync(response, "delete objects", ct);
    }

    private HttpRequestMessage Request(HttpMethod method, string route)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Supabase Storage is not configured (Supabase:Storage:Url / ServiceKey).");

        var request = new HttpRequestMessage(method, $"{StorageBase}/{route}");
        request.Headers.Add("apikey", _options.ServiceKey);

        // Legacy service_role keys are JWTs and go in Authorization too. The newer
        // sb_secret_ keys are not JWTs and are accepted from the apikey header alone.
        if (_options.ServiceKey.StartsWith("eyJ", StringComparison.Ordinal))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ServiceKey);

        return request;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string action, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;

        // Logged by the global handler; the body can name the bucket or path but
        // never contains the key, and it never reaches the client.
        var body = await response.Content.ReadAsStringAsync(ct);
        throw new HttpRequestException(
            $"Supabase Storage failed to {action}: {(int)response.StatusCode} {body}", null, response.StatusCode);
    }

    private sealed record SignedUploadBody([property: JsonPropertyName("url")] string Url);

    private sealed record ObjectInfoBody(
        [property: JsonPropertyName("size")] long? Size,
        [property: JsonPropertyName("content_type")] string? ContentType);

    private sealed record SignedDownloadBody(
        [property: JsonPropertyName("path")] string? Path,
        [property: JsonPropertyName("signedURL")] string? SignedUrl,
        [property: JsonPropertyName("error")] string? Error);
}
