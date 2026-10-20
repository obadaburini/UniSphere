using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Microsoft.Extensions.Options;

namespace UniSphere.Services.Email;

public sealed class EmailOptions
{
    public string Provider { get; set; } = "GmailSmtp";
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "UniSphere";
}

public sealed class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public bool EnableSsl { get; set; } = true;
}

public interface IEmailSender
{
    Task<bool> SendAsync(string recipient, string subject, string html, string plainText, CancellationToken cancellationToken = default);
}

public class SmtpEmailSender(IOptions<EmailOptions> emailOptions,
    IOptions<SmtpOptions> smtpOptions, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task<bool> SendAsync(string recipient, string subject, string html, string plainText, CancellationToken cancellationToken = default)
    {
        var email = emailOptions.Value;
        var smtp = smtpOptions.Value;
        if (!string.Equals(email.Provider, "GmailSmtp", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(smtp.Host) || smtp.Port is < 1 or > 65535 || smtp.Port == 465 ||
            string.IsNullOrWhiteSpace(smtp.Username) || string.IsNullOrWhiteSpace(smtp.Password) || !smtp.EnableSsl ||
            !MailAddress.TryCreate(email.FromAddress, out var address) || address.Address != email.FromAddress)
        {
            logger.LogWarning("SMTP email delivery is not configured.");
            return false;
        }
        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(email.FromAddress, email.FromName, Encoding.UTF8),
                Subject = subject,
                SubjectEncoding = Encoding.UTF8,
                BodyEncoding = Encoding.UTF8,
                HeadersEncoding = Encoding.UTF8,
                Body = plainText
            };
            message.To.Add(new MailAddress(recipient));
            message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(plainText, Encoding.UTF8, MediaTypeNames.Text.Plain));
            message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, MediaTypeNames.Text.Html));
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            await SendMessageAsync(message, smtp, timeout.Token);
            logger.LogInformation("Email delivery succeeded.");
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // Exception messages can contain server responses, recipients and credentials.
            logger.LogWarning("Email delivery failed ({FailureType}, {SmtpStatus}).", exception.GetType().Name,
                exception is SmtpException smtpException ? smtpException.StatusCode.ToString() : "None");
            return false;
        }
    }

    protected virtual async Task SendMessageAsync(MailMessage message, SmtpOptions options, CancellationToken cancellationToken)
    {
        using var client = new SmtpClient(options.Host, options.Port)
        {
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(options.Username, options.Password),
            // SmtpClient negotiates STARTTLS and fails if the server cannot provide it.
            EnableSsl = options.EnableSsl
        };
        await client.SendMailAsync(message, cancellationToken);
    }
}
