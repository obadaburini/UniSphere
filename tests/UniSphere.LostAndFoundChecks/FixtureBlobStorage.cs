using System.Collections.Concurrent;
using UniSphere.Services.Storage;

internal sealed class FixtureBlobStorage : IBlobStorageService
{
    private readonly ConcurrentDictionary<string, byte[]> images = new();
    public int Count => images.Count;
    public bool FailUpload { get; set; }
    public bool FailDelete { get; set; }
    public Func<string, Task>? BeforeUpload { get; set; }
    public int StreamReads { get; private set; }
    public int BodyDownloads { get; private set; }
    public Task<StoredImage?> OpenReadAsync(string name, string? ifNoneMatch, CancellationToken token)
    {
        StreamReads++;
        if (!images.TryGetValue(name, out var bytes)) return Task.FromResult<StoredImage?>(null);
        var etag = "\"" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(name).Concat(bytes).ToArray())) + "\"";
        if (etag == ifNoneMatch) return Task.FromResult<StoredImage?>(new(null, etag));
        BodyDownloads++;
        return Task.FromResult<StoredImage?>(new(new MemoryStream(bytes, writable: false), etag));
    }
    public async Task UploadAsync(string name, byte[] bytes, string contentType, CancellationToken token)
    {
        if (BeforeUpload != null) await BeforeUpload(name);
        token.ThrowIfCancellationRequested();
        images[name] = bytes.ToArray();
        if (FailUpload) throw new Azure.RequestFailedException(503, "Fixture upload failure");
    }
    public Task<byte[]?> ReadAsync(string name, CancellationToken token) =>
        Task.FromResult(images.TryGetValue(name, out var bytes) ? bytes.ToArray() : null);
    public Task DeleteAsync(string name, CancellationToken token)
    {
        if (FailDelete) throw new Azure.RequestFailedException(503, "Fixture cleanup failure");
        images.TryRemove(name, out _);
        return Task.CompletedTask;
    }
}
