using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace UniSphere.Services.Storage;

public sealed class BlobStorageService : IBlobStorageService
{
    private readonly BlobContainerClient container;

    public BlobStorageService(BlobContainerClient container) => this.container = container;

    public BlobStorageService(IConfiguration configuration)
    {
        var accountName = configuration["AzureBlobStorage:AccountName"] ?? "unispheretrainingstorage";
        var serviceUri = configuration["BlobStorage:ServiceUri"]
            ?? $"https://{accountName}.blob.core.windows.net";
        var containerName = configuration["BlobStorage:ContainerName"]
            ?? configuration["AzureBlobStorage:ContainerName"] ?? "lost-found-images";
        container = new BlobServiceClient(new Uri(serviceUri), new DefaultAzureCredential())
            .GetBlobContainerClient(containerName);
        // Use the existing private container; never change its access policy or issue SAS URLs.
    }

    public async Task UploadAsync(string name, byte[] bytes, string contentType, CancellationToken token)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        await container.GetBlobClient(name).UploadAsync(stream, new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All }
        }, token);
    }

    public async Task<byte[]?> ReadAsync(string name, CancellationToken token)
    {
        try { return (await container.GetBlobClient(name).DownloadContentAsync(token)).Value.Content.ToArray(); }
        catch (RequestFailedException ex) when (ex.Status == 404) { return null; }
    }

    public async Task<StoredImage?> OpenReadAsync(string name, string? ifNoneMatch, CancellationToken token)
    {
        try
        {
            var response = await container.GetBlobClient(name).DownloadStreamingAsync(new BlobDownloadOptions
            {
                Conditions = ifNoneMatch == null ? null : new BlobRequestConditions { IfNoneMatch = new ETag(ifNoneMatch) }
            }, token);
            // The SDK returns a response without a Value for 304.
            if (response.GetRawResponse().Status == 304)
            {
                response.GetRawResponse().Dispose();
                return new(null, ifNoneMatch);
            }
            return new(response.Value.Content, response.Value.Details.ETag.ToString());
        }
        catch (RequestFailedException ex) when (ex.Status == 304 && ifNoneMatch != null)
        { return new(null, ifNoneMatch); }
        catch (RequestFailedException ex) when (ex.Status == 404) { return null; }
    }

    public async Task DeleteAsync(string name, CancellationToken token) =>
        await container.GetBlobClient(name).DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: token);
}
