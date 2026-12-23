using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Linkivi.Screens;

/// <summary>What a device reads on its stream: a « revision » to show, or a « command » to carry out (ADR 0051).</summary>
internal sealed record ScreenNews(string Event, string Data)
{
    public const string Revision = "revision";

    public const string Command = "command";
}

/// <summary>
/// The devices listening for news, by screen: a new revision to show, an order, or the end when the screen is
/// deleted. In memory, since there is one server in V1 (ADR 0010).
/// </summary>
internal sealed class ScreenSignals
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Channel<ScreenNews>, byte>> listeners = new();

    /// <summary>More news than a device that reads its stream ever has waiting; the oldest go first when it no longer reads.</summary>
    private const int Capacity = 32;

    /// <summary>News for this screen until <see cref="Close"/>; dispose to stop listening.</summary>
    public Listener Listen(Guid screenId)
    {
        var channel = Channel.CreateBounded<ScreenNews>(new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropOldest });
        listeners.GetOrAdd(screenId, _ => new()).TryAdd(channel, 0);
        return new Listener(channel.Reader, () =>
        {
            if (listeners.TryGetValue(screenId, out var channels))
            {
                channels.TryRemove(channel, out _);
            }
        });
    }

    public void Notify(Guid screenId, string revision) => Send(screenId, new(ScreenNews.Revision, revision));

    /// <summary>An order for the device, as <see cref="Remote.ScreenCommands.OrderOf(Remote.ScreenCommand)"/> writes it.</summary>
    public void Order(Guid screenId, string order) => Send(screenId, new(ScreenNews.Command, order));

    private void Send(Guid screenId, ScreenNews news)
    {
        if (listeners.TryGetValue(screenId, out var channels))
        {
            foreach (var channel in channels.Keys)
            {
                channel.Writer.TryWrite(news);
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

    public sealed class Listener(ChannelReader<ScreenNews> news, Action stop) : IDisposable
    {
        public ChannelReader<ScreenNews> News => news;

        public void Dispose() => stop();
    }
}
