using System.Net.Mail;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Oip.Base.Services;

namespace Oip.Notifications.Base.Services;

/// <summary>
/// Provides channel-based notification functionality by dynamically discovering and managing notification channel
/// implementations for sending messages with optional attachments
/// </summary>
public class ChannelService(IServiceProvider serviceProvider, ILogger<ChannelService> logger)
{
    public List<INotificationChannel> Channels { get; } = CreateChannels(serviceProvider, logger);

    private static List<INotificationChannel> CreateChannels(IServiceProvider provider, ILogger logger)
    {
        var channels = new List<INotificationChannel>();
        var channelTypes = Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(INotificationChannel).IsAssignableFrom(t));
        foreach (var type in channelTypes)
        {
            try
            {
                channels.Add((INotificationChannel)ActivatorUtilities.CreateInstance(provider, type));
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error creating channel {Name}", type.Name);
            }
        }

        return channels;
    }

    /// <summary>
    /// Notification via all channels with attachments
    /// </summary>
    /// <param name="channelCode">Channel</param>
    /// <param name="user">User to notify</param>
    /// <param name="subject">Message subject</param>
    /// <param name="message">Message content</param>
    /// <param name="importanceLevel">Importance level</param>
    /// <param name="attachments">File attachments</param>
    public bool Notify(string channelCode, UserCacheDto user, string subject, string message, ImportanceLevel importanceLevel,
        Attachment[]? attachments = null)
    {
        return Notify(channelCode, new NotificationDto
        {
            User = new UserInfoDto { UserId = user.UserId, Email = user.Email, Phone = user.Phone ?? string.Empty },
            Subject = subject,
            Message = message,
            ImportanceLevel = importanceLevel,
            Attachment = attachments ?? []
        });
    }

    internal bool Notify(string channelCode, NotificationDto message)
    {
        var channel = Channels.FirstOrDefault(c => c.Code == channelCode);

        if (channel == null)
        {
            logger.LogError("Channel {ChannelCode} not found", channelCode);
            return false;
        }

        try
        {
            channel.ProcessNotify(message);
            return true;
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occured while notifying user {UserId} through channel {ChannelCode}",
                message.User.UserId, channelCode);
            return false;
        }
    }
}
