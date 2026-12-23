using System.Collections.Concurrent;
using System.Threading.Channels;
using HrManagement.Backend.Models;

namespace HrManagement.Backend.Services;

/// <summary>
/// Manages per-user Server-Sent Event (SSE) subscriber channels in memory.
/// Persistence happens in MongoDB first via PlatformModulesService;
/// this service handles live fan-out to all active tabs for a given user.
/// </summary>
public sealed class NotificationStreamService
{
    private readonly ConcurrentDictionary<int, ConcurrentDictionary<Guid, Channel<NotificationRecord>>> _subscribers = new();

    public (Guid ConnectionId, ChannelReader<NotificationRecord> Reader) Subscribe(int userId)
    {
        var connectionId = Guid.NewGuid();
        var channel = Channel.CreateBounded<NotificationRecord>(new BoundedChannelOptions(50)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

        var userChannels = _subscribers.GetOrAdd(userId, _ => new ConcurrentDictionary<Guid, Channel<NotificationRecord>>());
        userChannels[connectionId] = channel;
        return (connectionId, channel.Reader);
    }

    public void Unsubscribe(int userId, Guid connectionId)
    {
        if (!_subscribers.TryGetValue(userId, out var userChannels)) return;

        if (userChannels.TryRemove(connectionId, out var channel))
        {
            channel.Writer.TryComplete();
        }

        if (userChannels.IsEmpty)
        {
            _subscribers.TryRemove(userId, out _);
        }
    }

    public void Publish(NotificationRecord notification)
    {
        if (!_subscribers.TryGetValue(notification.RecipientUserId, out var userChannels)) return;

        foreach (var channel in userChannels.Values)
        {
            channel.Writer.TryWrite(notification);
        }
    }
}

