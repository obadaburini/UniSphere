using UniSphere.Services.LostAndFound;
using Microsoft.Extensions.Logging;

internal static class BlobStorageChecks
{
    public static async Task Run(ILostAndFoundImageStorage storage, FixtureBlobStorage blobs, string root, Action<bool, string> check)
    {
        var image = new ValidatedLostAndFoundImage(new byte[] { 1, 2, 3 }, ".jpg", "image/jpeg");
        var key = await storage.SaveAsync(image, false, default);
        check(key.StartsWith("blob/items/") && !Path.IsPathRooted(key) && (await storage.ReadAsync(key, default))!.SequenceEqual(image.Bytes), "Ordinary images round-trip through blob names");
        check(await storage.ReadPrivateAsync(key, default) == null, "Card storage read rejects ordinary images");
        check(await storage.OpenReadAsync(key, true, null, default) == null, "Card streaming rejects ordinary blob keys");
        await storage.DeleteAsync(key);
        check(await storage.ReadAsync(key, default) == null, "Missing blob returns null after deletion");
        blobs.FailUpload = true;
        try { await storage.SaveAsync(image, true, default); check(false, "Upload failure must propagate"); }
        catch (IOException) { check(blobs.Count == 0, "Failed upload removes partial blob for workflow rollback"); }
        finally { blobs.FailUpload = false; }
        foreach (var prefix in new[] { "private/", "/uploads/lost-and-found/" })
        {
            var name = Guid.NewGuid().ToString("N") + ".jpg";
            var folder = prefix == "private/" ? Path.Combine(root, "App_Data", "LostAndFound") : Path.Combine(root, "wwwroot", "uploads", "lost-and-found");
            Directory.CreateDirectory(folder);
            await File.WriteAllBytesAsync(Path.Combine(folder, name), image.Bytes);
            check((await storage.ReadAsync(prefix + name, default))!.SequenceEqual(image.Bytes), "Legacy local image remains readable: " + prefix);
            var streamed = await storage.OpenReadAsync(prefix + name, prefix == "private/", "\"stale\"", default);
            using (var content = streamed!.Content!)
            using (var copy = new MemoryStream())
            {
                await content.CopyToAsync(copy);
                check(copy.ToArray().SequenceEqual(image.Bytes) && streamed.ETag == null,
                    "Legacy image streams without caching or full-file buffering: " + prefix);
            }
            await storage.DeleteAsync(prefix + name);
            check(await storage.ReadAsync(prefix + name, default) == null, "Missing legacy image returns null: " + prefix);
            check(await storage.OpenReadAsync(prefix + name, false, null, default) == null, "Missing legacy stream returns null");
        }
        check(await storage.ReadAsync("private/../../outside.jpg", default) == null && await storage.ReadAsync("C:/old/missing.jpg", default) == null, "Legacy malformed and absolute paths fail safely");
        check(await storage.OpenReadAsync("private/../../outside.jpg", true, null, default) == null
            && await storage.OpenReadAsync("https://example.test/image.jpg", false, null, default) == null,
            "Streaming rejects traversal and external URLs");
    }
}

internal sealed class StorageLogCapture : ILoggerProvider, ILogger
{
    public System.Collections.Concurrent.ConcurrentQueue<(LogLevel Level, Exception? Exception, string Message)> Entries { get; } = new();
    public ILogger CreateLogger(string categoryName) => this;
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => Entries.Enqueue((logLevel, exception, formatter(state, exception)));
    public void Dispose() { }
}
