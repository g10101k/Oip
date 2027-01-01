using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Oip.Base.Services;

namespace Oip.Notifications.Base.Channels;

/// <summary>
/// Queues mail for the single SMTP delivery worker.
/// </summary>
public class SmtpChannel : INotificationChannel
{
    private readonly ILogger<SmtpChannel> _logger;
    private readonly CryptService _cryptService;
    private readonly SmtpSettings _settings;
    private readonly SemaphoreSlim _available = new(0);
    private readonly Lock _queueLock = new();

    public SmtpChannel(ILogger<SmtpChannel> logger, CryptService cryptService, IConfiguration configuration)
    {
        _logger = logger;
        _cryptService = cryptService;
        _settings = configuration.GetSection("SmtpSettings").Get<SmtpSettings>() ?? new SmtpSettings();

        if (string.IsNullOrWhiteSpace(_settings.MailFrom))
            throw new ArgumentException("MailFrom is required in SmtpSettings");
        if (string.IsNullOrWhiteSpace(_settings.SmtpHost))
            throw new ArgumentException("SmtpHost is required in SmtpSettings");
        if (_settings.RetryCount < 1 || _settings.ProcessingIntervalMs < 0)
            throw new ArgumentException("RetryCount must be positive and ProcessingIntervalMs cannot be negative.");

        MaxRetryCount = _settings.RetryCount;
        IsEnable = _settings.IsEnable;
    }

    /// <inheritdoc />
    public Queue<NotificationDto> Queue { get; set; } = new();

    /// <inheritdoc />
    public string Code { get; set; } = typeof(SmtpChannel).FullName!;

    /// <inheritdoc />
    public string Name { get; set; } = "Smtp client";

    /// <inheritdoc />
    public int MaxRetryCount { get; set; }

    /// <inheritdoc />
    public bool IsEnable { get; set; }

    /// <inheritdoc />
    public bool RequiresVerification { get; set; }

    public void OpenChannel() { }

    public void CloseChannel() { }

    /// <inheritdoc />
    public void ProcessNotify(NotificationDto message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsEnable)
            throw new InvalidOperationException("SMTP notifications are disabled.");

        lock (_queueLock)
            Queue.Enqueue(message);
        _available.Release();
    }

    internal async Task<NotificationDto> DequeueAsync(CancellationToken cancellationToken)
    {
        await _available.WaitAsync(cancellationToken);
        lock (_queueLock)
            return Queue.Dequeue();
    }

    internal async Task<SmtpResult> SendAsync(NotificationDto notification, CancellationToken cancellationToken)
    {
        var retries = 0;
        try
        {
            using var mail = new MailMessage(new MailAddress(_settings.MailFrom), new MailAddress(notification.User.Email))
            {
                Subject = notification.Subject,
                Body = notification.Message
            };
            foreach (var attachment in notification.Attachment)
                mail.Attachments.Add(attachment);

            // RetryCount historically includes the first attempt.
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await SendMailAsync(mail, cancellationToken);
                    return new SmtpResult(retries, null);
                }
                catch (SmtpException ex) when (retries + 1 < MaxRetryCount && (int)ex.StatusCode < 500)
                {
                    retries++;
                    _logger.LogWarning("SMTP attempt {Attempt} failed ({StatusCode}), retrying", retries, ex.StatusCode);
                    await Task.Delay(TimeSpan.FromMilliseconds((long)_settings.ProcessingIntervalMs * retries),
                        cancellationToken);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SMTP delivery failed for user {UserId}", notification.User.UserId);
            var error = ex is SmtpException smtp ? smtp.StatusCode.ToString() : ex.GetType().Name;
            return new SmtpResult(retries, error);
        }
    }

    protected virtual async Task SendMailAsync(MailMessage mail, CancellationToken cancellationToken)
    {
        using var client = new SmtpClient(_settings.SmtpHost, _settings.SmtpPort)
        {
            EnableSsl = _settings.EnableSsl
        };
        if (_settings.SmtpAuthenticationEnabled)
        {
            if (string.IsNullOrEmpty(_settings.SmtpPassword))
                throw new InvalidOperationException("SMTP authentication requires a password.");
            var password = _cryptService.Unprotect(_settings.SmtpPassword);
            if (string.IsNullOrEmpty(password))
                throw new InvalidOperationException("Cannot decrypt SMTP password.");
            client.Credentials = new NetworkCredential(_settings.SmtpUser, password);
        }

        // SmtpClient.Timeout only applies to synchronous sends.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(client.Timeout);
        try
        {
            await client.SendMailAsync(mail, timeout.Token);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
        {
            throw new SmtpException("SMTP send timed out.", ex);
        }
    }
}

internal readonly record struct SmtpResult(int Retries, string? Error);

internal class SmtpSettings
{
    public string MailFrom { get; set; } = string.Empty;
    public string SmtpHost { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public bool SmtpAuthenticationEnabled { get; set; } = true;
    public string SmtpUser { get; set; } = string.Empty;
    public string SmtpPassword { get; set; } = string.Empty;
    public bool IsEnable { get; set; } = true;

    public int RetryCount { get; set; } = 5;

    public int ProcessingIntervalMs { get; set; } = 100;
}
