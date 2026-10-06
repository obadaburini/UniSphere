using System.Collections.Concurrent;
using UniSphere.Services.Storage;

internal sealed class FixtureBlobStorage : IBlobStorageService
{
    private readonly ConcurrentDictionary<string, byte[]> images = new();
    public int Count => images.Count;
    public bool FailUpload { get; set; }
    public bool FailDelete { get; set; }
    public Task UploadAsync(string name, byte[] bytes, string contentType, CancellationToken token)
    {
        images[name] = bytes.ToArray();
        if (FailUpload) throw new Azure.RequestFailedException(503, "Fixture upload failure");
        return Task.CompletedTask;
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
