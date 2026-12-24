using System.Net;
using System.Threading.Channels;
using HabitTracker.Api.Endpoints;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.Identity;

namespace HabitTracker.Api.Email;

/// <summary>
/// Emails password-reset links. Requests are queued and handled here, after the API has answered, so the
/// answer and its timing are the same whether or not the address has an account.
/// </summary>
public sealed class PasswordResetMailer(
    IServiceScopeFactory scopes,
    MailSettings settings,
    TimeProvider time,
    ILogger<PasswordResetMailer> logger) : BackgroundService
{
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromHours(1);

    /// <summary>One email per account in this time, so nobody can flood someone's inbox.</summary>
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(2);

    private readonly Channel<string> _queue = Channel.CreateBounded<string>(
        new BoundedChannelOptions(200) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly Dictionary<string, DateTimeOffset> _lastSent = [];

    public void Request(string email) => _queue.Writer.TryWrite(email);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var email in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await HandleAsync(email, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Sending a password-reset email failed");
            }
        }
    }

    private async Task HandleAsync(string email, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByEmailAsync(email);
        if (user is null || AdminEndpoints.IsDeactivated(user))
            return;

        var now = time.GetUtcNow();
        foreach (var (id, _) in _lastSent.Where(x => now - x.Value >= Cooldown).ToList())
            _lastSent.Remove(id);
        if (!_lastSent.TryAdd(user.Id, now))
            return;

        var token = await users.GeneratePasswordResetTokenAsync(user);
        // After '#', so the token is never sent to a web server or written to its log.
        var link = $"{settings.AppUrl}/#reset-password?user={Uri.EscapeDataString(user.Id)}&token={Uri.EscapeDataString(token)}";
        try
        {
            await scope.ServiceProvider.GetRequiredService<IMailSender>().SendAsync(Compose(user.Email!, link), ct);
        }
        catch
        {
            _lastSent.Remove(user.Id); // nothing arrived, so let them try again at once
            throw;
        }
    }

    private static Mail Compose(string to, string link) => new(
        to,
        "Reset your Habit Tracker password",
        $"""
        Someone asked to reset the password of your Habit Tracker account.

        Choose a new password here (the link works once, for 1 hour):
        {link}

        If it wasn't you, ignore this email. Your password stays the same.
        """,
        $"""
        <div style="font-family:system-ui,Segoe UI,Arial,sans-serif;font-size:15px;line-height:1.5;color:#1f2328">
        <p>Someone asked to reset the password of your Habit Tracker account.</p>
        <p><a href="{WebUtility.HtmlEncode(link)}" style="display:inline-block;padding:10px 18px;border-radius:10px;background:#15803d;color:#fff;font-weight:600;text-decoration:none">Choose a new password</a></p>
        <p>The link works once, for 1 hour.</p>
        <p style="color:#6b7280">If it wasn't you, ignore this email. Your password stays the same.</p>
        </div>
        """);
}
