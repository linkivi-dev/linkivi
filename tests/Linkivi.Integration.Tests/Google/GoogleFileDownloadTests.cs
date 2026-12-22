using System.Net;
using Linkivi.Google;

namespace Linkivi.Integration.Tests.Google;

/// <summary>The files of Google Drive come from Google only, in https, redirections checked, never heavier than a media may be (ADR 0043).</summary>
public class GoogleFileDownloadTests
{
    private const string File = "https://www.googleapis.com/drive/v3/files/a?alt=media";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_access_goes_to_the_Drive_API_only_never_to_where_it_redirects()
    {
        var google = new Answers(uri => uri.Host == "www.googleapis.com" ? Redirect("https://doc-1.googleusercontent.com/a") : Body(new MemoryStream(new byte[1000])));
        using var download = Of(google);

        await using var kept = await download.GetAsync(File, 1000, "token", Ct);

        Assert.Equal((1000, 0), (kept.Length, kept.Position));
        Assert.Equal([("www.googleapis.com", "token"), ("doc-1.googleusercontent.com", null)], google.Asked);
    }

    [Theory]
    [InlineData("https://files.example.test/a")]
    [InlineData("https://storage.googleapis.com/a")]
    [InlineData("http://www.googleapis.com/a")]
    public async Task A_redirection_outside_Google_or_not_in_https_is_never_asked(string to)
    {
        var google = new Answers(_ => Redirect(to));
        using var download = Of(google);

        await Assert.ThrowsAsync<GoogleFileRefusedException>(() => download.GetAsync(File, 1000, "token", Ct));
        Assert.Single(google.Asked);
    }

    [Fact]
    public async Task What_Google_answers_tells_a_file_too_heavy_forbidden_or_asked_too_fast()
    {
        using var heavy = Of(new Answers(_ => Body(new MemoryStream(new byte[1001]))));
        using var forbidden = Of(new Answers(_ => new(HttpStatusCode.Forbidden) { Content = new StringContent("cannotDownloadFile") }));
        using var fast = Of(new Answers(_ => new(HttpStatusCode.TooManyRequests)));
        using var expired = Of(new Answers(_ => new(HttpStatusCode.Unauthorized)));

        await Assert.ThrowsAsync<GoogleFileTooHeavyException>(() => heavy.GetAsync(File, 1000, "token", Ct));
        await Assert.ThrowsAsync<GoogleFileRefusedException>(() => forbidden.GetAsync(File, 1000, "token", Ct));
        await Assert.ThrowsAsync<GoogleSlowException>(() => fast.GetAsync(File, 1000, "token", Ct));
        await Assert.ThrowsAsync<GoogleAccessException>(() => expired.GetAsync(File, 1000, "token", Ct));
    }

    [Fact]
    public async Task A_connection_that_falls_silent_is_given_up()
    {
        using var download = Of(new Answers(_ => Body(new SilentStream())));

        await Assert.ThrowsAsync<HttpRequestException>(() => download.GetAsync(File, 1000, "token", Ct));
    }

    private static GoogleFileDownload Of(Answers google) => new(google, TimeSpan.FromMilliseconds(200));

    private static HttpResponseMessage Body(Stream content) => new(HttpStatusCode.OK) { Content = new StreamContent(content) };

    private static HttpResponseMessage Redirect(string to) => new(HttpStatusCode.Found) { Headers = { Location = new Uri(to) } };

    /// <summary>Google's answers, and the hosts asked with the access they were given.</summary>
    private sealed class Answers(Func<Uri, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<(string Host, string? Access)> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add((request.RequestUri!.Host, request.Headers.Authorization?.Parameter));
            return Task.FromResult(answer(request.RequestUri!));
        }
    }

    /// <summary>A body that never comes.</summary>
    private sealed class SilentStream : MemoryStream
    {
        public override bool CanSeek => false;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }
}
