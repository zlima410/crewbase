using System.Collections.Concurrent;
using FlooringManager.Application.Photos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FlooringManager.IntegrationTests;

/// <summary>In-memory stand-in for Supabase Storage. Tests "upload" by calling <see cref="Put"/>.</summary>
public sealed class FakePhotoStorage : IPhotoStorage
{
    private readonly ConcurrentDictionary<string, StoredObjectInfo> _objects = new();

    public bool IsConfigured { get; set; } = true;
    public ConcurrentBag<string> SignedUploads { get; } = [];
    public ConcurrentBag<string> Deleted { get; } = [];

    public void Put(string path, long size, string contentType) => _objects[path] = new(size, contentType);
    public bool Has(string path) => _objects.ContainsKey(path);

    public Task<Uri> CreateSignedUploadUrlAsync(string path, CancellationToken ct)
    {
        SignedUploads.Add(path);
        return Task.FromResult(new Uri($"https://storage.test/upload/{path}?token=t"));
    }

    public Task<StoredObjectInfo?> GetInfoAsync(string path, CancellationToken ct) =>
        Task.FromResult(_objects.TryGetValue(path, out var info) ? info : null);

    public Task<IReadOnlyDictionary<string, Uri>> CreateSignedDownloadUrlsAsync(
        IReadOnlyCollection<string> paths, TimeSpan expiresIn, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, Uri>>(
            paths.ToDictionary(p => p, p => new Uri($"https://storage.test/download/{p}?token=d")));

    public Task DeleteAsync(IReadOnlyCollection<string> paths, CancellationToken ct)
    {
        foreach (var p in paths)
        {
            Deleted.Add(p);
            _objects.TryRemove(p, out _);
        }
        return Task.CompletedTask;
    }
}

/// <summary>SQLite host with <see cref="FakePhotoStorage"/> in place of Supabase Storage.</summary>
public sealed class PhotoApiFactory : ApiFactory
{
    public FakePhotoStorage Storage { get; } = new();

    protected override void ConfigureSettings(IWebHostBuilder builder) =>
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPhotoStorage>();
            services.AddSingleton<IPhotoStorage>(Storage);
        });
}
