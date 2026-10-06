using System.Net;
using Azure.Core.Pipeline;
using Azure.Storage.Blobs;
using UniSphere.Services.Storage;

internal static class ImageStreamingChecks
{
    public static async Task Run(Action<bool, string> check)
    {
        using var handler = new BlobHandler();
        using var http = new HttpClient(handler);
        var options = new BlobClientOptions { Transport = new HttpClientTransport(http) };
        options.Retry.MaxRetries = 0;
        var storage = new BlobStorageService(new BlobContainerClient(new Uri("https://fixture.blob.core.windows.net/private"), options));
        var image = await storage.OpenReadAsync("image.jpg", null, default);
        check(image?.ETag == "\"version1\"" && image.Content != null && handler.Body.Reads == 0,
            "Real Azure SDK streaming returns before consuming image bytes");
        using (var content = image!.Content!)
        using (var copy = new MemoryStream())
        {
            await content.CopyToAsync(copy);
            check(copy.ToArray().SequenceEqual(new byte[] { 1, 2, 3 }), "Azure stream returns exact image bytes");
        }
        check(handler.Body.Disposed, "Disposing image stream releases Azure response body");
        image = await storage.OpenReadAsync("image.jpg", "\"version1\"", default);
        check(image is { Content: null, ETag: "\"version1\"" } && handler.Requests == 2,
            "Real Azure SDK 304 is handled without accessing its unavailable Value or issuing a second request");
        handler.Status = HttpStatusCode.NotFound;
        check(await storage.OpenReadAsync("missing.jpg", null, default) == null, "Azure streaming 404 returns missing image");
        handler.Status = HttpStatusCode.Forbidden;
        try { await storage.OpenReadAsync("image.jpg", null, default); check(false, "Azure errors propagate"); }
        catch (Azure.RequestFailedException ex) { check(ex.Status == 403, "Azure authorization failures are not converted to cached responses"); }
    }

    private sealed class BlobHandler : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public int Requests { get; private set; }
        public TrackingStream Body { get; } = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            var status = Status == HttpStatusCode.OK && request.Headers.IfNoneMatch.ToString() == "\"version1\""
                ? HttpStatusCode.NotModified : Status;
            var response = new HttpResponseMessage(status) { RequestMessage = request };
            response.Headers.TryAddWithoutValidation("ETag", "\"version1\"");
            response.Headers.TryAddWithoutValidation("x-ms-blob-type", "BlockBlob");
            response.Content = status == HttpStatusCode.OK ? new StreamContent(Body) : new ByteArrayContent([]);
            response.Content.Headers.ContentLength = status == HttpStatusCode.OK ? 3 : 0;
            response.Content.Headers.LastModified = DateTimeOffset.UtcNow;
            return Task.FromResult(response);
        }
    }

    private sealed class TrackingStream() : MemoryStream(new byte[] { 1, 2, 3 }, writable: false)
    {
        public int Reads { get; private set; }
        public bool Disposed { get; private set; }
        public override int Read(byte[] buffer, int offset, int count) { Reads++; return base.Read(buffer, offset, count); }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        { Reads++; return base.ReadAsync(buffer, token); }
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
    }
}
