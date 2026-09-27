using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using UniSphere.Services.LostAndFound;

internal static class ProviderChecks
{
    public static async Task Run(Action<bool, string> check)
    {
        var handler = new ProviderHandler();
        using var http = new HttpClient(handler);
        var missing = new AzureUniversityCardReader(http, Options.Create(new UniversityCardReaderOptions()));
        check(!(await missing.ReadAsync([1], "image/png", default)).Success && handler.Calls == 0, "Missing Azure config fails without network call");
        var configured = new AzureUniversityCardReader(http, Options.Create(new UniversityCardReaderOptions
        { Endpoint = "https://fixture.cognitiveservices.azure.com", ApiKey = "fixture-not-a-secret", ModelId = "unisphere-university-card-v1" }));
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
        check(!(await configured.ReadAsync([1], "image/png", default)).Success, "Incomplete Azure response fails gracefully");
        handler.Json = "invalid json";
        check(!(await configured.ReadAsync([1], "image/png", default)).Success, "Malformed Azure JSON fails gracefully");
        handler.ForeignLocation = true;
        var before = handler.Calls;
        check(!(await configured.ReadAsync([1], "image/png", default)).Success && handler.Calls == before + 1, "Azure key never sent to a foreign operation location");
        handler.ForeignLocation = false; handler.Fail = true;
        check(!(await configured.ReadAsync([1], "image/png", default)).Success, "Azure HTTP error fails gracefully");
    }

    private sealed class ProviderHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public bool CorrectRequest { get; private set; }
        public bool ForeignLocation { get; set; }
        public bool Fail { get; set; }
        public string Json { get; set; } = """
            {"status":"succeeded","analyzeResult":{"documents":[{"fields":{"StudentName":{"valueString":"Owner name"},"UniversityNumber":{"valueString":"202212345"},"major":{"valueString":"Computing"},"Faculty":{"valueString":"Technology"}}}]}}
            """;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            if (Fail) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            if (request.Method == HttpMethod.Post)
            {
                CorrectRequest = request.RequestUri!.AbsolutePath.EndsWith("/unisphere-university-card-v1:analyze")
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
