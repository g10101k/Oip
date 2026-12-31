using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Oip.Notifications.Base.Channels;
using Oip.Notifications.Base.Data.Contexts;
using DeliveryState = Oip.Notifications.Base.Data.Enums.DeliveryStatus;

namespace Oip.Notifications.Base.Services;

internal sealed class SmtpDeliveryWorker(
    ChannelService channels,
    IServiceScopeFactory scopes,
    ILogger<SmtpDeliveryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var smtp = channels.Channels.OfType<SmtpChannel>().SingleOrDefault();
        if (smtp is null)
            return;

        while (!stoppingToken.IsCancellationRequested)
        {
            var message = await smtp.DequeueAsync(stoppingToken);
            try
            {
                var result = await smtp.SendAsync(message, stoppingToken);
                if (message.DeliveryId is long id)
                    await RecordResultAsync(id, result);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // A failed database write must never trigger another SMTP send.
                logger.LogError(ex, "Error processing SMTP delivery {DeliveryId}", message.DeliveryId);
            }
        }
    }

    private async Task RecordResultAsync(long id, SmtpResult result)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        var delivery = await db.NotificationDeliveries.Include(d => d.NotificationUser)
            .SingleAsync(d => d.NotificationDeliveryId == id);
        delivery.RetryCount = result.Retries;
        delivery.ErrorMessage = result.Error;
        delivery.Status = result.Error is null ? DeliveryState.Sent : DeliveryState.Failed;
        if (result.Error is null)
            delivery.NotificationUser.SentAt = delivery.SentAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
    }
}
