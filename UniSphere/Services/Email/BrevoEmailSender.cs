using System.Net.Http.Json;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace UniSphere.Services.Email;

public sealed class BrevoOptions
{
    public string ApiKey { get; set; } = "";
}

public sealed class BrevoEmailSender(HttpClient client, IOptions<EmailOptions> emailOptions,
    IOptions<BrevoOptions> brevoOptions, ILogger<BrevoEmailSender> logger) : IEmailSender
{
    public async Task<bool> SendAsync(string recipient, string subject, string html, string plainText,
        CancellationToken cancellationToken = default)
    {
        var email = emailOptions.Value;
        var apiKey = brevoOptions.Value.ApiKey;
        if (string.IsNullOrWhiteSpace(apiKey) ||
            !MailAddress.TryCreate(email.FromAddress, out var sender) || sender.Address != email.FromAddress)
        {
            logger.LogWarning("Brevo email delivery is not configured.");
            return false;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email")
        {
            Content = JsonContent.Create(new
            {
                sender = new { name = email.FromName, email = sender.Address },
                to = new[] { new { email = recipient } },
                subject,
                htmlContent = html,
                textContent = plainText
            })
        };
        request.Headers.Add("api-key", apiKey);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.IsSuccessStatusCode) return true;
            logger.LogWarning("Brevo rejected email delivery (StatusCode={StatusCode}).", (int)response.StatusCode);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Brevo email delivery timed out.");
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning("Brevo email delivery failed (FailureType={FailureType}).", exception.GetType().Name);
        }
        return false;
    }
}
