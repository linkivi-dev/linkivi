using Microsoft.AspNetCore.Http;

namespace Linkivi.Screens.Player;

/// <summary>
/// The live stream of a device (ADR 0010): the revision to show at once, then each new one, and a
/// comment now and then so that proxies keep the connection open.
/// </summary>
internal static class PlayerEvents
{
    public static async Task StreamAsync(HttpContext http, Screen screen, PlayerService player, ScreenSignals signals, TimeSpan keepAlive, CancellationToken cancellationToken)
    {
        using var listener = signals.Listen(screen.Id);
        http.Response.ContentType = "text/event-stream";
        http.Response.Headers.CacheControl = "no-cache";
        http.Response.Headers["X-Accel-Buffering"] = "no";
        await WriteAsync(http, Revision(await player.RevisionAsync(screen, cancellationToken).ConfigureAwait(false)), cancellationToken).ConfigureAwait(false);
        try
        {
            while (true)
            {
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                wait.CancelAfter(keepAlive);
                bool more;
                try
                {
                    more = await listener.Revisions.WaitToReadAsync(wait.Token).ConfigureAwait(false);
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

                while (listener.Revisions.TryRead(out var revision))
                {
                    await WriteAsync(http, Revision(revision), cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private static string Revision(string revision) => $"event: revision\ndata: {revision}\n\n";

    private static async Task WriteAsync(HttpContext http, string text, CancellationToken cancellationToken)
    {
        await http.Response.WriteAsync(text, cancellationToken).ConfigureAwait(false);
        await http.Response.Body.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
