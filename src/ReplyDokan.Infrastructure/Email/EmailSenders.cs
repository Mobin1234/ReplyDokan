using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using ReplyDokan.Infrastructure.Identity;

namespace ReplyDokan.Infrastructure.Email;

/// <summary>appsettings "Email:Smtp" section. Free provider: Brevo (300/din), Mailjet, Gmail app password.</summary>
public sealed class SmtpOptions
{
    public const string Section = "Email:Smtp";

    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public string FromEmail { get; set; } = "no-reply@replydokan.local";
    public string FromName { get; set; } = "ReplyDokan";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host);
}

public interface IAppEmailSender
{
    Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default);
}

/// <summary>MailKit diye asol SMTP pathano.</summary>
public sealed class SmtpAppEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpAppEmailSender> logger) : IAppEmailSender
{
    public async Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        var o = options.Value;
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(o.FromName, o.FromEmail));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = subject;
        message.Body = new TextPart("html") { Text = htmlBody };

        using var client = new SmtpClient();
        var host = o.Host ?? throw new InvalidOperationException("Email:Smtp:Host config-e nai.");
        await client.ConnectAsync(host, o.Port, SecureSocketOptions.StartTlsWhenAvailable, ct);
        if (!string.IsNullOrEmpty(o.UserName))
        {
            await client.AuthenticateAsync(o.UserName, o.Password ?? string.Empty, ct);
        }
        await client.SendAsync(message, ct);
        await client.DisconnectAsync(true, ct);

        logger.LogInformation("Email sent to {To}: {Subject}", toEmail, subject);
    }
}

/// <summary>
/// Shudhu local development: SMTP config na thakle email pathay na, log-e (console/Seq) link likhe dey.
/// Production-e Program.cs eta allow kore na.
/// </summary>
public sealed class LogOnlyAppEmailSender(ILogger<LogOnlyAppEmailSender> logger) : IAppEmailSender
{
    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        logger.LogWarning("[DEV EMAIL] To: {To} | Subject: {Subject} | Body: {Body}", toEmail, subject, htmlBody);
        return Task.CompletedTask;
    }
}

/// <summary>ASP.NET Core Identity-r email (password reset ityadi) IAppEmailSender diye pathay.</summary>
public sealed class IdentityEmailSender(IAppEmailSender sender) : IEmailSender<ApplicationUser>
{
    public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink) =>
        sender.SendAsync(email, "ReplyDokan: email confirm korun",
            $"""<p>Assalamu alaikum,</p><p>Apnar email confirm korte <a href="{confirmationLink}">ekhane click korun</a>.</p>""");

    public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink) =>
        sender.SendAsync(email, "ReplyDokan: password reset",
            $"""<p>Assalamu alaikum,</p><p>Notun password dite <a href="{resetLink}">ekhane click korun</a>.</p><p>Apni request na kore thakle ei email ignore korun.</p>""");

    public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) =>
        sender.SendAsync(email, "ReplyDokan: password reset code",
            $"<p>Apnar password reset code: <b>{resetCode}</b></p>");
}
