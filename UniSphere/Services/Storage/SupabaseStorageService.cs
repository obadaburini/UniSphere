using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace UniSphere.Services.Storage;

public sealed class SupabaseStorageService : IBlobStorageService
{
    private static readonly Regex ObjectKey = new(
        @"\A(?:blob/(?:private|items)|maintenance|campus/buildings)/[a-f0-9]{32}\.(?:jpe?g|png|webp)\z",
        RegexOptions.CultureInvariant);
    private readonly IHttpClientFactory clients;
    private readonly Uri storageUrl;
    private readonly string bucket;
    private readonly string secretKey;
    private volatile bool privateBucketVerified;

    public SupabaseStorageService(IHttpClientFactory clients, IConfiguration configuration)
    {
        this.clients = clients;
        var url = configuration["SupabaseStorage:Url"];
        var bucketName = configuration["SupabaseStorage:Bucket"];
        var key = configuration["SupabaseStorage:SecretKey"];
        if (!Uri.TryCreate(url, UriKind.Absolute, out var projectUrl) || projectUrl.Scheme != Uri.UriSchemeHttps ||
            !projectUrl.IsDefaultPort || projectUrl.AbsolutePath != "/" ||
            projectUrl.Query.Length != 0 || projectUrl.Fragment.Length != 0 || projectUrl.UserInfo.Length != 0 ||
            !Regex.IsMatch(projectUrl.Host, @"\A[a-z0-9]+\.supabase\.co\z", RegexOptions.CultureInvariant))
            throw new InvalidOperationException("SupabaseStorage:Url must be the project HTTPS URL on supabase.co.");
        if (bucketName == null || !Regex.IsMatch(bucketName, @"\A[a-zA-Z0-9_-]{1,100}\z", RegexOptions.CultureInvariant))
            throw new InvalidOperationException("SupabaseStorage:Bucket must be a valid private bucket name.");
        if (key == null || !Regex.IsMatch(key, @"\Asb_secret_[A-Za-z0-9_-]+\z", RegexOptions.CultureInvariant))
            throw new InvalidOperationException("SupabaseStorage:SecretKey must be a server-side Supabase secret key.");

        storageUrl = new Uri(projectUrl, "/storage/v1/");
        bucket = bucketName;
        secretKey = key;
    }

    public async Task UploadAsync(string name, byte[] bytes, string contentType, CancellationToken token)
    {
        ValidateObjectKey(name);
        await EnsurePrivateBucketAsync(token);
        using var request = CreateRequest(HttpMethod.Post, $"object/{bucket}/{name}");
        request.Headers.Add("x-upsert", "false");
        request.Headers.CacheControl = new CacheControlHeaderValue { MaxAge = TimeSpan.Zero };
        request.Content = new ByteArrayContent(bytes);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var response = await SendAsync(request, token);
        EnsureSuccess(response);
    }

    public async Task<byte[]?> ReadAsync(string name, CancellationToken token)
    {
        var image = await OpenReadAsync(name, null, token);
        if (image?.Content is not { } stream) return null;
        await using (stream)
        {
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, token);
            return buffer.ToArray();
        }
    }

    public async Task<StoredImage?> OpenReadAsync(string name, string? ifNoneMatch, CancellationToken token)
    {
        ValidateObjectKey(name);
        await EnsurePrivateBucketAsync(token);
        using var request = CreateRequest(HttpMethod.Get, $"object/authenticated/{bucket}/{name}");
        if (EntityTagHeaderValue.TryParse(ifNoneMatch, out var validator))
            request.Headers.IfNoneMatch.Add(validator);

        var response = await SendAsync(request, token);
        try
        {
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            if (response.StatusCode == HttpStatusCode.NotModified)
                return new(null, response.Headers.ETag?.ToString() ?? ifNoneMatch);

            EnsureSuccess(response);
            var stream = await response.Content.ReadAsStreamAsync(token);
            var image = new StoredImage(stream, response.Headers.ETag?.ToString());
            // The caller owns the HTTP content stream and closes it after serving the image.
            response = null;
            return image;
        }
        finally
        {
            response?.Dispose();
        }
    }

    public async Task DeleteAsync(string name, CancellationToken token)
    {
        ValidateObjectKey(name);
        await EnsurePrivateBucketAsync(token);
        using var request = CreateRequest(HttpMethod.Delete, $"object/{bucket}");
        request.Content = JsonContent.Create(new { prefixes = new[] { name } });
        using var response = await SendAsync(request, token);
        EnsureSuccess(response);
    }

    private async Task EnsurePrivateBucketAsync(CancellationToken token)
    {
        if (privateBucketVerified) return;
        using var request = CreateRequest(HttpMethod.Get, $"bucket/{bucket}");
        using var response = await SendAsync(request, token);
        EnsureSuccess(response);
        try
        {
            using var metadata = await response.Content.ReadFromJsonAsync<JsonDocument>(token);
            if (metadata?.RootElement.ValueKind != JsonValueKind.Object ||
                !metadata.RootElement.TryGetProperty("public", out var visibility) ||
                visibility.ValueKind != JsonValueKind.False)
                throw new IOException("Supabase Storage requires a private bucket.");
        }
        catch (JsonException)
        {
            throw new IOException("Could not verify the Supabase bucket visibility.");
        }
        privateBucketVerified = true;
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, new Uri(storageUrl, path));
        request.Headers.Add("apikey", secretKey);
        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        using var client = clients.CreateClient("SupabaseStorage");
        try
        {
            return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new IOException("Supabase Storage request timed out.");
        }
        catch (HttpRequestException)
        {
            throw new IOException("Could not reach Supabase Storage.");
        }
    }

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            throw new IOException($"Supabase Storage returned HTTP {(int)response.StatusCode}.");
    }

    private static void ValidateObjectKey(string name)
    {
        if (!ObjectKey.IsMatch(name))
            throw new IOException("Invalid storage object key.");
    }
}
