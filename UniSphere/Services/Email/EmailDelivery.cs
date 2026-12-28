using System.Net.Mail;
using System.Diagnostics;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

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
    public int Port { get; set; } = 465;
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
            string.IsNullOrWhiteSpace(smtp.Host) || smtp.Port is not (465 or 587) ||
            string.IsNullOrWhiteSpace(smtp.Username) || string.IsNullOrWhiteSpace(smtp.Password) || !smtp.EnableSsl ||
            !MailAddress.TryCreate(email.FromAddress, out var address) || address.Address != email.FromAddress)
        {
            logger.LogWarning("SMTP email delivery is not configured.");
            return false;
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(SendTimeout);
        var watch = Stopwatch.StartNew();
        var phase = "Prepare";
        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(email.FromName, email.FromAddress));
            message.To.Add(new MailboxAddress("", recipient));
            message.Subject = subject;
            message.Body = new BodyBuilder { TextBody = plainText, HtmlBody = html }.ToMessageBody();
            await SendMessageAsync(message, smtp, timeout.Token, next => phase = next);
            logger.LogInformation("SMTP delivery succeeded (Phase={Phase}, ElapsedMs={ElapsedMs}).",
                phase, watch.ElapsedMilliseconds);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("SMTP delivery canceled (Reason={Reason}, Phase={Phase}, ElapsedMs={ElapsedMs}).",
                "RequestAborted", phase, watch.ElapsedMilliseconds);
            throw;
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            logger.LogWarning("SMTP delivery canceled (Reason={Reason}, Phase={Phase}, ElapsedMs={ElapsedMs}).",
                "InternalTimeout", phase, watch.ElapsedMilliseconds);
            return false;
        }
        catch (Exception exception)
        {
            // Exception messages can contain server responses, recipients and credentials.
            logger.LogWarning("SMTP delivery failed (Phase={Phase}, ElapsedMs={ElapsedMs}, FailureType={FailureType}).",
                phase, watch.ElapsedMilliseconds, exception.GetType().Name);
            return false;
        }
    }

    protected virtual TimeSpan SendTimeout => TimeSpan.FromSeconds(15);

    protected virtual async Task SendMessageAsync(MimeMessage message, SmtpOptions options, CancellationToken cancellationToken, Action<string> setPhase)
    {
        using var client = new MailKit.Net.Smtp.SmtpClient();
        setPhase(options.Port == 465 ? "ConnectAndTls" : "ConnectAndStartTls");
        await client.ConnectAsync(options.Host, options.Port,
            options.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, cancellationToken);
        setPhase("Authenticate");
        await client.AuthenticateAsync(options.Username, options.Password, cancellationToken);
        setPhase("Send");
        await client.SendAsync(message, cancellationToken);
    }
}
