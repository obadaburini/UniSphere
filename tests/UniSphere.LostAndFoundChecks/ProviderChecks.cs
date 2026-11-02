using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using UniSphere.Services.LostAndFound;

internal static class ProviderChecks
{
    public static async Task Run(Action<bool, string> check)
    {
        var handler = new ProviderHandler();
        var logs = new OcrLogger();
        using var http = new HttpClient(handler);
        var missing = new AzureUniversityCardReader(http, Options.Create(new UniversityCardReaderOptions()), logs);
        var missingResult = await missing.ReadAsync([1], "image/png", default);
        check(!missingResult.Success && missingResult.FailureReason == UniversityCardReadResult.ConfigurationUnavailable && handler.Calls == 0,
            "Missing Azure config reports configuration failure without a network call");
        var configured = new AzureUniversityCardReader(http, Options.Create(new UniversityCardReaderOptions
        { Endpoint = "https://fixture.cognitiveservices.azure.com", ApiKey = "fixture-not-a-secret", ModelId = "unisphere-university-card-v2" }), logs);
        var result = await configured.ReadAsync([1], "image/png", default);
        check(result.IsValid && result.Major == "Computing", "Azure exact lowercase major field is mapped");
        check(handler.CorrectRequest, "Azure request uses configured model, API version, key header and image stream");
        handler.Json = handler.Json.Replace(",\"Faculty\":{\"valueString\":\"Technology\"}", "");
        var withoutFaculty = await configured.ReadAsync([1], "image/png", default);
        check(withoutFaculty.IsValid && withoutFaculty.Faculty == null, "Azure card without Faculty succeeds with all primary fields");
        check(UniversityCardContact.Email("202301366") == "202301366@zu.edu.jo", "Admin email uses the exact valid owner number");
        check(UniversityCardContact.TeamsUrl("202301366") == "https://teams.microsoft.com/l/chat/0/0?users=202301366%40zu.edu.jo", "Teams HTTPS chat link encodes the university account");
        var draft = "Hello Test & Student,\nمرحباً؟ # +";
        check(UniversityCardContact.TeamsUrl("202301366", draft) == "https://teams.microsoft.com/l/chat/0/0?users=202301366%40zu.edu.jo&message=" + Uri.EscapeDataString(draft), "Teams message safely encodes Arabic, newlines and query delimiters");
        foreach (var invalid in new string?[] { null, "", "123", "202301366\n", "20230136x", "202301366@evil.test" })
            check(UniversityCardContact.Email(invalid) == null && UniversityCardContact.TeamsUrl(invalid) == null, "Invalid owner number cannot generate a contact link");
        handler.Json = "{\"status\":\"succeeded\",\"analyzeResult\":{\"documents\":[{\"fields\":{}}]}}";
        var incomplete = await configured.ReadAsync([1], "image/png", default);
        check(incomplete.FailureReason == UniversityCardReadResult.Unreadable, "Missing card fields are reported as unreadable image data");
        handler.Json = "invalid json";
        var malformed = await configured.ReadAsync([1], "image/png", default);
        check(malformed.FailureReason == UniversityCardReadResult.ServiceUnavailable, "Malformed provider response is not reported as an unclear image");
        handler.ForeignLocation = true;
        var before = handler.Calls;
        check((await configured.ReadAsync([1], "image/png", default)).FailureReason == UniversityCardReadResult.ServiceUnavailable
            && handler.Calls == before + 1, "Azure key never sent to a foreign operation location");
        handler.ForeignLocation = false; handler.Fail = true;
        check((await configured.ReadAsync([1], "image/png", default)).FailureReason == UniversityCardReadResult.ServiceUnavailable,
            "Azure HTTP errors are reported as service failures");
        handler.FailureStatus = HttpStatusCode.Unauthorized;
        check((await configured.ReadAsync([1], "image/png", default)).FailureReason == UniversityCardReadResult.ServiceUnavailable,
            "Azure authentication errors are reported as service failures");
        handler.Fail = false;
        handler.Json = "{\"status\":\"failed\"}";
        check((await configured.ReadAsync([1], "image/png", default)).FailureReason == UniversityCardReadResult.ServiceUnavailable,
            "Azure operation failures are reported as service failures");
        handler.ThrowNetwork = true;
        check((await configured.ReadAsync([1], "image/png", default)).FailureReason == UniversityCardReadResult.ServiceUnavailable,
            "Azure network failures are reported as service failures");
        handler.ThrowNetwork = false;
        using (var canceled = new CancellationTokenSource())
        {
            canceled.Cancel();
            try { await configured.ReadAsync([1], "image/png", canceled.Token); throw new Exception("Cancellation was swallowed"); }
            catch (OperationCanceledException) when (canceled.IsCancellationRequested) { }
        }
        var timed = new AzureUniversityCardReader(http, Options.Create(new UniversityCardReaderOptions
        { Endpoint = "https://fixture.cognitiveservices.azure.com", ApiKey = "fixture-not-a-secret", Timeout = TimeSpan.FromMilliseconds(10) }), logs);
        check((await timed.ReadAsync([1], "image/png", default)).FailureReason == UniversityCardReadResult.ServiceUnavailable,
            "Azure timeout is reported as a service failure");
        foreach (var category in new[] { "Configuration", "Analysis", "OperationLocation", "ProviderResponse", "ProviderHttp", "Authentication", "Network", "ProviderOperation", "UserCanceled", "ProviderTimeout" })
            check(logs.Entries.Any(e => Equals(e["Category"], category)), "OCR diagnostics classify " + category);
        check(logs.Entries.All(e => e.ContainsKey("Stage") && e.ContainsKey("ElapsedMs") && e.ContainsKey("TraceId")),
            "OCR diagnostics carry structured phase, duration and safe correlation ID");
        var serialized = System.Text.Json.JsonSerializer.Serialize(logs.Entries);
        check(!serialized.Contains("fixture-not-a-secret") && !serialized.Contains("Owner name") && !serialized.Contains("202212345") &&
            !serialized.Contains("cognitiveservices") && !serialized.Contains("valueString"), "OCR logs exclude credentials, card fields and provider bodies");
    }

    private sealed class OcrLogger : Microsoft.Extensions.Logging.ILogger<AzureUniversityCardReader>
    {
        public List<Dictionary<string, object?>> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel level) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel level, Microsoft.Extensions.Logging.EventId id, TState state,
            Exception? error, Func<TState, Exception?, string> format)
        { if (state is IEnumerable<KeyValuePair<string, object?>> fields) Entries.Add(fields.ToDictionary(x => x.Key, x => x.Value)); }
    }

    private sealed class ProviderHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public bool CorrectRequest { get; private set; }
        public bool ForeignLocation { get; set; }
        public bool Fail { get; set; }
        public bool ThrowNetwork { get; set; }
        public HttpStatusCode FailureStatus { get; set; } = HttpStatusCode.ServiceUnavailable;
        public string Json { get; set; } = """
            {"status":"succeeded","analyzeResult":{"documents":[{"fields":{"StudentName":{"valueString":"Owner name"},"UniversityNumber":{"valueString":"202212345"},"major":{"valueString":"Computing"},"Faculty":{"valueString":"Technology"}}}]}}
            """;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            if (ThrowNetwork) throw new HttpRequestException("Sensitive synthetic provider diagnostic");
            if (Fail) return Task.FromResult(new HttpResponseMessage(FailureStatus));
            if (request.Method == HttpMethod.Post)
            {
                CorrectRequest = request.RequestUri!.AbsolutePath.EndsWith("/unisphere-university-card-v2:analyze")
                    && request.RequestUri.Query.Contains("2024-11-30") && request.Headers.Contains("Ocp-Apim-Subscription-Key")
                    && request.Content?.Headers.ContentType?.MediaType == "image/png";
                var response = new HttpResponseMessage(HttpStatusCode.Accepted);
                response.Headers.Add("Operation-Location", ForeignLocation ? "https://foreign.example/result" : "https://fixture.cognitiveservices.azure.com/result");
                return Task.FromResult(response);
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Json, Encoding.UTF8, "application/json") });
        }
    }
}
