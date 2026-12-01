using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Linkivi.Screens;

/// <summary>
/// The devices listening for news, by screen: a new revision to show, or the end when the screen is
/// deleted. In memory, since there is one server in V1 (ADR 0010).
/// </summary>
internal sealed class ScreenSignals
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Channel<string>, byte>> listeners = new();

    /// <summary>Revisions for this screen until <see cref="Close"/>; dispose to stop listening.</summary>
    public Listener Listen(Guid screenId)
    {
        var channel = Channel.CreateBounded<string>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });
        listeners.GetOrAdd(screenId, _ => new()).TryAdd(channel, 0);
        return new Listener(channel.Reader, () =>
        {
            if (listeners.TryGetValue(screenId, out var channels))
            {
                channels.TryRemove(channel, out _);
            }
        });
    }

    public void Notify(Guid screenId, string revision)
    {
        if (listeners.TryGetValue(screenId, out var channels))
        {
            foreach (var channel in channels.Keys)
            {
                channel.Writer.TryWrite(revision);
            }
        }
    }

    /// <summary>The screen is deleted: its devices are told by the end of their stream.</summary>
    public void Close(Guid screenId)
    {
        if (listeners.TryRemove(screenId, out var channels))
        {
            foreach (var channel in channels.Keys)
            {
                channel.Writer.TryComplete();
            }
        }
    }

    public sealed class Listener(ChannelReader<string> revisions, Action stop) : IDisposable
    {
        public ChannelReader<string> Revisions => revisions;

        public void Dispose() => stop();
    }
}
