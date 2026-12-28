namespace UniSphere.Services.Storage;

// A null Content denotes a successful conditional read (304), not a missing image.
public sealed record StoredImage(Stream? Content, string? ETag);

public interface IBlobStorageService
{
    Task UploadAsync(string name, byte[] bytes, string contentType, CancellationToken token);
    Task<byte[]?> ReadAsync(string name, CancellationToken token);
    Task<StoredImage?> OpenReadAsync(string name, string? ifNoneMatch, CancellationToken token);
    Task DeleteAsync(string name, CancellationToken token);
}
