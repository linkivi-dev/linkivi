using System.Net;
using Linkivi.Canva;

namespace Linkivi.Integration.Tests.Canva;

/// <summary>The files of an export come from Canva only, in https, redirections checked, and never heavier than a media may be (ADR 0036).</summary>
public class CanvaFileDownloadTests
{
    private const string Page = "https://export-download.canva.com/exports/page-1.png";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_file_of_a_Canva_host_is_kept_whole_with_or_without_its_length_announced()
    {
        using var announced = new CanvaFileDownload(new Answers(_ => File(new byte[1000])));
        using var unannounced = new CanvaFileDownload(new Answers(_ => File(new byte[1000], announce: false)));

        await using var first = await announced.GetAsync(Page, 1000, Ct);
        await using var second = await unannounced.GetAsync(Page, 1000, Ct);

        Assert.Equal((1000, 0), (first.Length, first.Position));
        Assert.Equal(1000, second.Length);
    }

    [Fact]
    public async Task The_share_received_is_told_as_the_file_arrives_when_its_length_is_announced()
    {
        using var download = new CanvaFileDownload(new Answers(_ => File(new byte[200_000])));
        var shares = new List<double>();

        await using var file = await download.GetAsync(Page, 1_000_000, new Told(shares.Add), Ct);

        Assert.True(shares.Count >= 2, $"{shares.Count} shares told.");
        Assert.Equal(1, shares[^1]);
        Assert.Equal(shares.Order(), shares);
    }

    [Theory]
    [InlineData("http://export-download.canva.com/page.png")]
    [InlineData("https://export-download.canva.com:8443/page.png")]
    [InlineData("https://canva.com.example.test/page.png")]
    [InlineData("https://notcanva.com/page.png")]
    [InlineData("https://127.0.0.1/page.png")]
    [InlineData("file:///etc/passwd")]
    [InlineData("page.png")]
    public async Task An_address_outside_the_Canva_hosts_in_https_is_never_asked(string address)
    {
        var asked = new Answers(_ => File(new byte[10]));
        using var download = new CanvaFileDownload(asked);

        await Assert.ThrowsAsync<CanvaFileRefusedException>(() => download.GetAsync(address, 1000, Ct));
        Assert.Empty(asked.Asked);
    }

    [Fact]
    public async Task A_redirection_is_followed_only_to_a_Canva_host_in_https()
    {
        var inside = new Answers(uri => uri.Host == "export-download.canva.com"
            ? Redirect("https://cdn.canva.com/page.png") : File(new byte[10]));
        var outside = new Answers(uri => uri.Host == "export-download.canva.com"
            ? Redirect("https://files.example.test/page.png") : File(new byte[10]));
        var plain = new Answers(_ => Redirect("http://cdn.canva.com/page.png"));
        var endless = new Answers(_ => Redirect("/again"));
        using var toInside = new CanvaFileDownload(inside);
        using var toOutside = new CanvaFileDownload(outside);
        using var toPlain = new CanvaFileDownload(plain);
        using var toEndless = new CanvaFileDownload(endless);

        await using var kept = await toInside.GetAsync(Page, 1000, Ct);
        await Assert.ThrowsAsync<CanvaFileRefusedException>(() => toOutside.GetAsync(Page, 1000, Ct));
        await Assert.ThrowsAsync<CanvaFileRefusedException>(() => toPlain.GetAsync(Page, 1000, Ct));
        await Assert.ThrowsAsync<CanvaFileRefusedException>(() => toEndless.GetAsync(Page, 1000, Ct));

        Assert.Equal(["export-download.canva.com", "cdn.canva.com"], inside.Asked.Select(u => u.Host));
        Assert.Equal(["export-download.canva.com"], outside.Asked.Select(u => u.Host));
        Assert.Equal(6, endless.Asked.Count);
    }

    [Fact]
    public async Task A_file_heavier_than_a_media_may_be_is_refused_announced_or_not()
    {
        using var announced = new CanvaFileDownload(new Answers(_ => File(new byte[1001])));
        using var unannounced = new CanvaFileDownload(new Answers(_ => File(new byte[1001], announce: false)));

        await Assert.ThrowsAsync<CanvaFileRefusedException>(() => announced.GetAsync(Page, 1000, Ct));
        await Assert.ThrowsAsync<CanvaFileRefusedException>(() => unannounced.GetAsync(Page, 1000, Ct));
    }

    private static HttpResponseMessage File(byte[] content, bool announce = true)
    {
        HttpContent body = announce ? new ByteArrayContent(content) : new StreamContent(new UnannouncedStream(content));
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = body };
    }

    private static HttpResponseMessage Redirect(string to) =>
        new(HttpStatusCode.Found) { Headers = { Location = new Uri(to, UriKind.RelativeOrAbsolute) } };

    /// <summary>Canva's answers, by address, and the addresses asked.</summary>
    private sealed class Answers(Func<Uri, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<Uri> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!);
            return Task.FromResult(answer(request.RequestUri!));
        }
    }

    /// <summary>A body whose length is not known in advance, as a chunked answer.</summary>
    private sealed class UnannouncedStream(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }

    private sealed class Told(Action<double> told) : IProgress<double>
    {
        public void Report(double value) => told(value);
    }
}
