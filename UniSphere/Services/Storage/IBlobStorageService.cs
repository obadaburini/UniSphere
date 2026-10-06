namespace UniSphere.Services.Storage;

public interface IBlobStorageService
{
    Task UploadAsync(string name, byte[] bytes, string contentType, CancellationToken token);
    Task<byte[]?> ReadAsync(string name, CancellationToken token);
    Task DeleteAsync(string name, CancellationToken token);
}
