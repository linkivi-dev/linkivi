using Linkivi.Screens.Remote;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Screens.Player;

/// <summary>
/// The live stream of a device (ADR 0010): the revision to show at once, then each new one, the orders of a person (ADR 0051), and a
/// comment now and then so that proxies keep the connection open.
/// </summary>
internal static class PlayerEvents
{
    public static async Task StreamAsync(HttpContext http, Screen screen, PlayerService player, ScreenCommands commands, ScreenSignals signals, TimeSpan keepAlive, CancellationToken cancellationToken)
    {
        using var listener = signals.Listen(screen.Id);
        http.Response.ContentType = "text/event-stream";
        http.Response.Headers.CacheControl = "no-cache";
        http.Response.Headers["X-Accel-Buffering"] = "no";
        await WriteAsync(http, new ScreenNews(ScreenNews.Revision, await player.RevisionAsync(screen, cancellationToken).ConfigureAwait(false)), cancellationToken).ConfigureAwait(false);
        foreach (var order in await commands.WaitingAsync(screen.Id, cancellationToken).ConfigureAwait(false))
        {
            await WriteAsync(http, new ScreenNews(ScreenNews.Command, order), cancellationToken).ConfigureAwait(false);
        }

        try
        {
            while (true)
            {
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                wait.CancelAfter(keepAlive);
                bool more;
                try
                {
                    more = await listener.News.WaitToReadAsync(wait.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    await WriteAsync(http, ": keep-alive\n\n", cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (!more)
                {
                    return;
                }

                while (listener.News.TryRead(out var news))
                {
                    await WriteAsync(http, news, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private static Task WriteAsync(HttpContext http, ScreenNews news, CancellationToken cancellationToken) =>
        WriteAsync(http, $"event: {news.Event}\ndata: {news.Data}\n\n", cancellationToken);

    private static async Task WriteAsync(HttpContext http, string text, CancellationToken cancellationToken)
    {
        await http.Response.WriteAsync(text, cancellationToken).ConfigureAwait(false);
        await http.Response.Body.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
