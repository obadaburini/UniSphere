using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace UniSphere.Services.LostAndFound;

public record UniversityCardReadResult(bool Success, string? StudentName = null, string? UniversityNumber = null,
    string? Major = null, string? Faculty = null, string? FailureReason = null)
{
    public const string Unreadable = "The uploaded image does not appear to be a valid university ID card, or its required details could not be read. Please upload a clear image of the full card.";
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
    public string? Endpoint { get; set; }
    public string ModelId { get; set; } = "unisphere-university-card-v1";
    public string? ApiKey { get; set; }
}

public sealed class AzureUniversityCardReader(HttpClient http, IOptions<UniversityCardReaderOptions> options)
    : IUniversityCardReader
{
    public async Task<UniversityCardReadResult> ReadAsync(byte[] image, string contentType, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!Uri.TryCreate(settings.Endpoint, UriKind.Absolute, out var endpoint) || endpoint.Scheme != "https"
            || !string.IsNullOrEmpty(endpoint.UserInfo) || string.IsNullOrWhiteSpace(settings.ApiKey) || string.IsNullOrWhiteSpace(settings.ModelId))
            return new(false, FailureReason: "University card reading is currently unavailable. Please try again later.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        try
        {
            var url = $"{endpoint.AbsoluteUri.TrimEnd('/')}/documentintelligence/documentModels/{Uri.EscapeDataString(settings.ModelId)}:analyze?api-version=2024-11-30";
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("Ocp-Apim-Subscription-Key", settings.ApiKey);
            request.Content = new ByteArrayContent(image);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            using var response = await http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode || !response.Headers.TryGetValues("Operation-Location", out var locations)
                || !Uri.TryCreate(locations.FirstOrDefault(), UriKind.Absolute, out var operation)
                || operation.Scheme != endpoint.Scheme || operation.Authority != endpoint.Authority)
                return new(false, FailureReason: UniversityCardReadResult.Unreadable);

            for (var attempt = 0; attempt < 30; attempt++)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), timeout.Token);
                using var poll = new HttpRequestMessage(HttpMethod.Get, operation);
                poll.Headers.Add("Ocp-Apim-Subscription-Key", settings.ApiKey);
                using var result = await http.SendAsync(poll, timeout.Token);
                if (!result.IsSuccessStatusCode) break;
                using var json = JsonDocument.Parse(await result.Content.ReadAsStringAsync(timeout.Token));
                var root = json.RootElement;
                var status = root.GetProperty("status").GetString();
                if (status is "failed" or "canceled") break;
                if (status != "succeeded") continue;
                var documents = root.GetProperty("analyzeResult").GetProperty("documents");
                if (documents.GetArrayLength() != 1) break;
                var fields = documents[0].GetProperty("fields");
                string? Field(string name) => fields.TryGetProperty(name, out var field)
                    && field.TryGetProperty("valueString", out var value) && value.ValueKind == JsonValueKind.String
                    ? value.GetString()?.Trim() : null;
                var extracted = new UniversityCardReadResult(true, Field("StudentName"), Field("UniversityNumber"), Field("major"), Field("Faculty"));
                return extracted.IsValid ? extracted : new(false, FailureReason: UniversityCardReadResult.Unreadable);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            // Never return provider responses, credentials, paths, or extracted PII in errors.
        }
        return new(false, FailureReason: UniversityCardReadResult.Unreadable);
    }
}
