using System.Net;
using System.Net.Sockets;
using System.Text;
using Linkivi.Feeds;
using Microsoft.Extensions.Options;

namespace Linkivi.Integration.Tests.Feeds;

/// <summary>
/// The protected outgoing calls on the real network (applications.md, rule 49; ADR 0024): a server of this machine answers, yet nothing is
/// read from it; a read cancelled by the caller is not taken for a feed that does not answer.
/// </summary>
public sealed class WebFeedSourceTests : IDisposable
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly TcpListener listener = new(IPAddress.Loopback, 0);

    private readonly WebFeedSource source = new(Options.Create(new FeedOptions { TimeoutSeconds = 3 }));

    public WebFeedSourceTests() => listener.Start();

    private int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

    [Fact]
    public async Task A_server_of_this_machine_is_never_read_even_when_it_answers()
    {
        var answering = AnswerAsync("<rss version=\"2.0\"><channel><title>Interne</title></channel></rss>");

        var local = await source.GetAsync(new Uri($"http://127.0.0.1:{Port}/rss"), 2 * 1024 * 1024, Ct);
        var named = await source.GetAsync(new Uri($"http://localhost:{Port}/rss"), 2 * 1024 * 1024, Ct);
        var mapped = await source.GetAsync(new Uri($"http://[::ffff:127.0.0.1]:{Port}/rss"), 2 * 1024 * 1024, Ct);

        Assert.Null(local);
        Assert.Null(named);
        Assert.Null(mapped);
        Assert.False(answering.IsCompleted);
    }

    [Fact]
    public async Task A_read_cancelled_by_the_caller_throws_instead_of_saying_unreachable()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.GetAsync(new Uri("https://demo.linkivi.test/rss"), 1024, cancelled.Token));
    }

    /// <summary>Answers one request, if one ever comes.</summary>
    private async Task AnswerAsync(string body)
    {
        using var client = await listener.AcceptTcpClientAsync(Ct);
        var bytes = Encoding.UTF8.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/rss+xml\r\nContent-Length: {Encoding.UTF8.GetByteCount(body)}\r\n\r\n{body}");
        await client.GetStream().WriteAsync(bytes, Ct);
    }

    public void Dispose()
    {
        listener.Dispose();
        source.Dispose();
    }
}
