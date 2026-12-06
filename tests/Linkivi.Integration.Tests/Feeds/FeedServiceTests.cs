using Linkivi.Feeds;
using Linkivi.Feeds.Contracts;
using Linkivi.Modularity;

namespace Linkivi.Integration.Tests.Feeds;

/// <summary>Checking a feed, the 15 minutes between two reads, a feed that breaks down, its images, per organization (rules 48 to 52).</summary>
public class FeedServiceTests
{
    private const string Demo = FakeFeedSource.Demo;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly FakeFeedSource source = new();
    private readonly FeedCache cache = new();
    private readonly Clock clock = new();

    private FeedService For(Guid organization)
    {
        var current = new CurrentOrganization();
        current.Enter(organization);
        return new FeedService(cache, source, current, clock);
    }

    [Fact]
    public async Task Checking_says_what_the_address_is()
    {
        var feeds = For(Guid.NewGuid());

        var found = await feeds.CheckAsync($"  {Demo} ", Ct);
        var empty = await feeds.CheckAsync("https://demo.linkivi.test/vide.xml", Ct);

        Assert.Equal(FeedStatus.Found, found.Status);
        Assert.Equal(("Horizon SA — Actualités", 5), (found.News!.Title, found.News.Articles.Count));
        Assert.Equal("Nouveau site de Genève ouvert au public", found.News.Articles[0].Title);
        Assert.Equal([true, false, true, true, false], found.News.Articles.Select(a => a.Image is not null));
        Assert.Equal(3, found.News.Articles.Select(a => a.Image).OfType<string>().Distinct().Count());
        Assert.Equal((FeedStatus.Found, 0), (empty.Status, empty.News!.Articles.Count));
        Assert.Equal(FeedStatus.NotAFeed, (await feeds.CheckAsync("https://demo.linkivi.test/page.html", Ct)).Status);
        Assert.Equal(FeedStatus.Unreachable, (await feeds.CheckAsync("https://inconnu.test/rss", Ct)).Status);
        Assert.Equal(FeedStatus.Invalid, (await feeds.CheckAsync("ftp://demo.linkivi.test/rss", Ct)).Status);
        Assert.Equal(FeedStatus.Invalid, (await feeds.CheckAsync("actualites", Ct)).Status);
        Assert.Equal(FeedStatus.Invalid, (await feeds.CheckAsync("https://demo.linkivi.test/" + new string('a', 500), Ct)).Status);
    }

    [Fact]
    public async Task A_feed_is_read_again_after_15_minutes_only()
    {
        var feeds = For(Guid.NewGuid());

        await feeds.LatestAsync(Demo, Ct);
        clock.Pass(TimeSpan.FromMinutes(14));
        await feeds.LatestAsync(Demo, Ct);
        var before = source.Asked[Demo];
        clock.Pass(TimeSpan.FromMinutes(2));
        await feeds.LatestAsync(Demo, Ct);

        Assert.Equal(1, before);
        Assert.Equal(2, source.Asked[Demo]);
    }

    [Fact]
    public async Task A_feed_that_breaks_down_keeps_its_last_articles_and_says_since_when()
    {
        var feeds = For(Guid.NewGuid());
        await feeds.LatestAsync(Demo, Ct);
        source.Break(Demo);
        clock.Pass(TimeSpan.FromMinutes(16));
        var broken = clock.GetUtcNow();

        var kept = await feeds.LatestAsync(Demo, Ct);
        clock.Pass(TimeSpan.FromHours(2));
        var still = await feeds.LatestAsync(Demo, Ct);
        var failing = feeds.Failing([Demo, "https://demo.linkivi.test/atom.xml"]);

        Assert.Equal(5, kept!.Articles.Count);
        Assert.Equal(broken, still!.FailingSince);
        Assert.Equal(broken, Assert.Single(failing).Value);
        Assert.Null(await feeds.LatestAsync("https://inconnu.test/rss", Ct));
    }

    [Fact]
    public async Task An_image_is_served_only_among_the_kept_articles_and_per_organization()
    {
        var horizon = For(Guid.NewGuid());
        var other = For(Guid.NewGuid());
        await horizon.LatestAsync(Demo, Ct);

        var key = (await horizon.LatestAsync(Demo, Ct))!.Articles[2].Image!;

        var image = await horizon.ImageAsync(Demo, key, Ct);

        Assert.Equal("image/png", image!.ContentType);
        Assert.NotEmpty(image.Content);
        Assert.Null(await horizon.ImageAsync(Demo, "0123456789abcdef", Ct));
        Assert.Null(await horizon.ImageAsync("https://demo.linkivi.test/atom.xml", key, Ct));
        Assert.Null(await other.ImageAsync(Demo, key, Ct));
        Assert.Empty(other.Failing([Demo]));
    }

    [Fact]
    public async Task Retrying_reads_a_failed_feed_again_at_once_but_a_found_one_waits_a_minute()
    {
        var feeds = For(Guid.NewGuid());
        const string Late = "https://demo.linkivi.test/plus-tard.xml";

        var down = await feeds.CheckAsync(Late, Ct);
        source.Serve(Late, """<rss version="2.0"><channel><title>Plus tard</title></channel></rss>""");
        var back = await feeds.CheckAsync(Late, Ct);
        await feeds.CheckAsync(Late, Ct);

        Assert.Equal(FeedStatus.Unreachable, down.Status);
        Assert.Equal(FeedStatus.Found, back.Status);
        Assert.Equal(2, source.Asked[Late]);
    }

    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => now;

        public void Pass(TimeSpan time) => now += time;
    }
}
