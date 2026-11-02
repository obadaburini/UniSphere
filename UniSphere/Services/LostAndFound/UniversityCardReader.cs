using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace UniSphere.Services.LostAndFound;

public record UniversityCardReadResult(bool Success, string? StudentName = null, string? UniversityNumber = null,
    string? Major = null, string? Faculty = null, string? FailureReason = null)
{
    public const string Unreadable = "The uploaded image does not appear to be a valid university ID card, or its required details could not be read. Please upload a clear image of the full card.";
    public const string ConfigurationUnavailable = "University card verification is not configured. Please contact the administrator.";
    public const string ServiceUnavailable = "University card verification is temporarily unavailable. Please try again later or contact the administrator.";
    public bool IsValid => Success && ValidText(StudentName) && ValidText(Major)
        && (string.IsNullOrWhiteSpace(Faculty) || ValidText(Faculty))
        && UniversityNumber != null && Regex.IsMatch(UniversityNumber, @"\A[0-9]{9}\z");
    private static bool ValidText(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 200
        && value.Any(char.IsLetter) && !value.Any(char.IsControl);
}

public interface IUniversityCardReader
{
    Task<UniversityCardReadResult> ReadAsync(byte[] image, string contentType, CancellationToken cancellationToken);
}

public class UniversityCardReaderOptions
{
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(60);
    public string? Endpoint { get; set; }
    public string ModelId { get; set; } = "unisphere-university-card-v2";
    public string? ApiKey { get; set; }
}

public sealed class AzureUniversityCardReader(HttpClient http, IOptions<UniversityCardReaderOptions> options, ILogger<AzureUniversityCardReader>? logger = null)
    : IUniversityCardReader
{
    public async Task<UniversityCardReadResult> ReadAsync(byte[] image, string contentType, CancellationToken cancellationToken)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var trace = System.Diagnostics.Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
        var stage = "Configuration";
        UniversityCardReadResult Fail(string category)
        {
            logger?.LogWarning("OCR failed. Stage={Stage} Category={Category} ElapsedMs={ElapsedMs} TraceId={TraceId}",
                stage, category, watch.ElapsedMilliseconds, trace);
            return new(false, FailureReason: category switch
            {
                "Configuration" => UniversityCardReadResult.ConfigurationUnavailable,
                "Analysis" => UniversityCardReadResult.Unreadable,
                _ => UniversityCardReadResult.ServiceUnavailable
            });
        }
        var settings = options.Value;
        if (!Uri.TryCreate(settings.Endpoint, UriKind.Absolute, out var endpoint) || endpoint.Scheme != "https"
            || !string.IsNullOrEmpty(endpoint.UserInfo) || string.IsNullOrWhiteSpace(settings.ApiKey) || string.IsNullOrWhiteSpace(settings.ModelId))
            return Fail("Configuration");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(settings.Timeout);
        try
        {
            stage = "Submit";
            var url = $"{endpoint.AbsoluteUri.TrimEnd('/')}/documentintelligence/documentModels/{Uri.EscapeDataString(settings.ModelId)}:analyze?api-version=2024-11-30";
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("Ocp-Apim-Subscription-Key", settings.ApiKey);
            request.Content = new ByteArrayContent(image);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            using var response = await http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode) return Fail(response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden ? "Authentication" : "ProviderHttp");
            if (!response.Headers.TryGetValues("Operation-Location", out var locations)
                || !Uri.TryCreate(locations.FirstOrDefault(), UriKind.Absolute, out var operation)
                || operation.Scheme != endpoint.Scheme || operation.Authority != endpoint.Authority)
                return Fail("OperationLocation");

            stage = "Poll";
            for (var attempt = 0; attempt < 30; attempt++)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), timeout.Token);
                using var poll = new HttpRequestMessage(HttpMethod.Get, operation);
                poll.Headers.Add("Ocp-Apim-Subscription-Key", settings.ApiKey);
                using var result = await http.SendAsync(poll, timeout.Token);
                if (!result.IsSuccessStatusCode) return Fail(result.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden ? "Authentication" : "ProviderHttp");
                stage = "Parse";
                using var json = JsonDocument.Parse(await result.Content.ReadAsStringAsync(timeout.Token));
                var root = json.RootElement;
                var status = root.GetProperty("status").GetString();
                if (status is "failed" or "canceled") return Fail("ProviderOperation");
                if (status != "succeeded") { stage = "Poll"; continue; }
                var documents = root.GetProperty("analyzeResult").GetProperty("documents");
                if (documents.GetArrayLength() != 1) return Fail("Analysis");
                var fields = documents[0].GetProperty("fields");
                string? Field(string name) => fields.TryGetProperty(name, out var field)
                    && field.TryGetProperty("valueString", out var value) && value.ValueKind == JsonValueKind.String
                    ? value.GetString()?.Trim() : null;
                var extracted = new UniversityCardReadResult(true, Field("StudentName"), Field("UniversityNumber"), Field("major"), Field("Faculty"));
                return extracted.IsValid ? extracted : Fail("Analysis");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Fail("UserCanceled");
            throw;
        }
        catch (OperationCanceledException) { return Fail("ProviderTimeout"); }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            return Fail(ex is HttpRequestException ? "Network" : "ProviderResponse");
        }
        return Fail("ProviderTimeout");
    }
}
