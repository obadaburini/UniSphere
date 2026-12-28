using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UniSphere;
using UniSphere.Models;
using UniSphere.Services.Email;

internal static class StudentAuthTestSupport
{
    public static StudentAuthEmailService Email(UserManager<ApplicationUser> users, IServiceProvider services, RecordingEmailSender? sender = null) =>
        new((UniSphere.Data.ApplicationDbContext)services.GetService(typeof(UniSphere.Data.ApplicationDbContext))!, users, sender ?? new RecordingEmailSender(),
            (IStringLocalizer<SharedResource>)services.GetService(typeof(IStringLocalizer<SharedResource>))!, NullLogger<StudentAuthEmailService>.Instance);
}

internal sealed class RecordingEmailSender : IEmailSender
{
    public List<(string Recipient, string Subject, string Html, string Plain)> Messages { get; } = [];
    public bool Succeed { get; set; } = true;
    public Task<bool> SendAsync(string recipient, string subject, string html, string plainText, CancellationToken cancellationToken = default)
    {
        Messages.Add((recipient, subject, html, plainText));
        return Task.FromResult(Succeed);
    }
}

internal sealed class TestEnvironment : IWebHostEnvironment
{
    public string EnvironmentName { get; set; } = "Development";
    public string ApplicationName { get; set; } = "UniSphere";
    public string ContentRootPath { get; set; } = "";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    public string WebRootPath { get; set; } = "";
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
}
