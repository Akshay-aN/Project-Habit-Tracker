using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace HabitTracker.Api.Email;

public record Mail(string To, string Subject, string Text, string Html);

/// <summary>Sends one email. Tests replace it.</summary>
public interface IMailSender
{
    Task SendAsync(Mail mail, CancellationToken ct);
}

/// <summary>
/// Email settings, from configuration: Email:Host, Email:Port (587), Email:User, Email:Password, Email:From,
/// and App:Url, the web address that links in emails open. Any SMTP provider works; see docs/deploy-azure.md.
/// </summary>
public sealed class MailSettings(IConfiguration config)
{
    public string? Host => config["Email:Host"];
    public int Port => config.GetValue("Email:Port", 587);
    public string? User => config["Email:User"];
    public string? Password => config["Email:Password"];
    public string? From => config["Email:From"];

    /// <summary>Set by hand, never taken from the request: a forged Host header could send people to another site.</summary>
    public string? AppUrl => config["App:Url"]?.TrimEnd('/');

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host) && MailboxAddress.TryParse(From, out _) && Uri.TryCreate(AppUrl, UriKind.Absolute, out _);
}

/// <summary>Sends through an SMTP server, always over an encrypted connection.</summary>
public sealed class SmtpMailSender(MailSettings settings) : IMailSender
{
    public async Task SendAsync(Mail mail, CancellationToken ct)
    {
        using var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(settings.From!));
        message.To.Add(MailboxAddress.Parse(mail.To));
        message.Subject = mail.Subject;
        message.Body = new BodyBuilder { TextBody = mail.Text, HtmlBody = mail.Html }.ToMessageBody();

        using var smtp = new SmtpClient { Timeout = 30_000 };
        var security = settings.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await smtp.ConnectAsync(settings.Host!, settings.Port, security, ct);
        if (!string.IsNullOrEmpty(settings.User))
            await smtp.AuthenticateAsync(settings.User, settings.Password ?? "", ct);
        await smtp.SendAsync(new SendRequest(message), ct);
        await smtp.DisconnectAsync(quit: true, ct);
    }
}
