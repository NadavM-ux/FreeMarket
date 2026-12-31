using System.Collections.Concurrent;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace AiShop.Services;

public record EmailMessage(string To, string Subject, string Html, string Text);

/// <summary>What happened to one email. Result: "Sent", "Saved" (no SMTP account, or a demo address) or "Failed".</summary>
public record EmailLogEntry(int Id, DateTime At, EmailMessage Message, string Result, string Detail);

/// <summary>
/// Sends the shop's emails over SMTP, in the background: a customer never waits for the mail server,
/// and a mail server that is down never breaks an order.
///   request -> Queue() -> this service, one email at a time -> SMTP server (TLS), or a file when it cannot be sent
/// </summary>
public class EmailSender : BackgroundService
{
    private const int LogSize = 50;
    private readonly Channel<EmailMessage> _queue = Channel.CreateBounded<EmailMessage>(new BoundedChannelOptions(500) { SingleReader = true });
    private readonly ConcurrentQueue<EmailLogEntry> _log = new();
    private readonly IOptionsMonitor<SmtpOptions> _options;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<EmailSender> _logger;
    private int _lastId;

    public EmailSender(IOptionsMonitor<SmtpOptions> options, IWebHostEnvironment env, ILogger<EmailSender> logger)
    {
        _options = options;
        _env = env;
        _logger = logger;
    }

    /// <summary>The last emails, newest first. Kept in memory for the admin's Email page.</summary>
    public IReadOnlyList<EmailLogEntry> Recent => _log.Reverse().ToList();

    public void Queue(EmailMessage message)
    {
        if (!_queue.Writer.TryWrite(message)) _logger.LogWarning("The email queue is full. \"{Subject}\" was dropped.", message.Subject);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            await DeliverAsync(message, stoppingToken);
        }
    }

    /// <summary>True when an email to this address really leaves the computer.</summary>
    public bool WillSendTo(string address) => _options.CurrentValue.IsConfigured && !IsDemoAddress(address);

    /// <summary>example.com and the endings below are reserved: no mailbox exists there. The demo customers use them.</summary>
    public static bool IsDemoAddress(string address)
    {
        var domain = address[(address.LastIndexOf('@') + 1)..].Trim().ToLowerInvariant();
        return new[] { "example.com", "example.org", "example.net" }.Any(d => domain == d || domain.EndsWith("." + d))
            || new[] { ".example", ".test", ".invalid", ".localhost" }.Any(domain.EndsWith);
    }

    /// <summary>Sends one email now and reports what happened. It never throws because of a mail problem.</summary>
    public async Task<EmailLogEntry> DeliverAsync(EmailMessage message, CancellationToken ct)
    {
        var smtp = _options.CurrentValue;
        string result, detail;
        try
        {
            if (WillSendTo(message.To))
            {
                await SendAsync(message, smtp, ct);
                (result, detail) = ("Sent", $"Accepted by {smtp.Host}");
            }
            else
            {
                SaveToOutbox(message, smtp);
                (result, detail) = ("Saved", smtp.IsConfigured ? "Demo address, no real mailbox" : "No SMTP account is set");
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            (result, detail) = ("Failed", Explain(ex, smtp));
            _logger.LogWarning("Email \"{Subject}\" was not sent: {Reason}", message.Subject, detail);
            try { SaveToOutbox(message, smtp); } catch (Exception e) { _logger.LogWarning(e, "The email could not be saved either."); }
        }

        var entry = new EmailLogEntry(Interlocked.Increment(ref _lastId), DateTime.Now, message, result, detail);
        _log.Enqueue(entry);
        while (_log.Count > LogSize) _log.TryDequeue(out _);
        return entry;
    }

    private static async Task SendAsync(EmailMessage message, SmtpOptions smtp, CancellationToken ct)
    {
        using var mail = Build(message, smtp);
        using var client = new SmtpClient(smtp.Host, smtp.Port)
        {
            EnableSsl = smtp.UseTls,
            // Google shows an app password in four groups; the spaces are not part of it.
            Credentials = new NetworkCredential(smtp.User, smtp.Host.EndsWith("gmail.com") ? smtp.Password.Replace(" ", "") : smtp.Password)
        };
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(smtp.TimeoutSeconds));
        await client.SendMailAsync(mail, limit.Token);
    }

    private void SaveToOutbox(EmailMessage message, SmtpOptions smtp)
    {
        var folder = Path.GetFullPath(Path.Combine(_env.ContentRootPath, smtp.OutboxFolder));
        Directory.CreateDirectory(folder);
        using var mail = Build(message, smtp);
        using var client = new SmtpClient { DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory, PickupDirectoryLocation = folder };
        client.Send(mail);
    }

    private static MailMessage Build(EmailMessage message, SmtpOptions smtp)
    {
        var mail = new MailMessage(new MailAddress(smtp.FromAddress, smtp.FromName, Encoding.UTF8), new MailAddress(message.To))
        {
            Subject = message.Subject,
            SubjectEncoding = Encoding.UTF8,
            Body = message.Text,                 // for mail programs that show plain text only
            BodyEncoding = Encoding.UTF8
        };
        mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.Html, Encoding.UTF8, "text/html"));
        return mail;
    }

    private static string Explain(Exception ex, SmtpOptions smtp)
    {
        if (ex is OperationCanceledException) return $"{smtp.Host} did not answer within {smtp.TimeoutSeconds} seconds.";
        if (ex is FormatException) return "The email address is not valid.";
        var text = ex.Message + " " + ex.InnerException?.Message;
        if (text.Contains("5.7.") || text.Contains("not authenticated", StringComparison.OrdinalIgnoreCase))
            return $"{smtp.Host} refused the login. Check Smtp:User and Smtp:Password (Gmail needs an app password, not your normal one).";
        if (ex.InnerException is System.Security.Authentication.AuthenticationException || ex is System.Security.Authentication.AuthenticationException)
            return $"No secure connection to {smtp.Host}: its certificate is not trusted.";
        if (ex.InnerException is System.Net.Sockets.SocketException || ex.InnerException?.InnerException is System.Net.Sockets.SocketException)
            return $"{smtp.Host}:{smtp.Port} cannot be reached.";
        return ex.Message;
    }
}
