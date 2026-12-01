using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Linkivi.Screens;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>The rules of the screens that need no database.</summary>
public class ScreenRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("482913", "482913")]
    [InlineData(" 482 913 ", "482913")]
    [InlineData("48291", null)]
    [InlineData("4829134", null)]
    [InlineData("48a913", null)]
    [InlineData(null, null)]
    public void A_typed_code_is_six_digits_spaces_aside(string? typed, string? code) =>
        Assert.Equal(code, ScreenTokens.Normalize(typed));

    [Fact]
    public void Ten_refusals_in_ten_minutes_block_the_person_for_ten_minutes()
    {
        var clock = new ManualClock(Now);
        var attempts = new CodeAttempts(clock);
        var person = Guid.NewGuid();
        for (var refusal = 1; refusal < CodeAttempts.MaxRefusals; refusal++)
        {
            Assert.False(attempts.Refuse(person));
        }

        clock.Now += TimeSpan.FromMinutes(9);
        Assert.False(attempts.IsBlocked(person));
        Assert.True(attempts.Refuse(person));
        Assert.True(attempts.IsBlocked(person));
        Assert.False(attempts.IsBlocked(Guid.NewGuid()));
        clock.Now += TimeSpan.FromMinutes(10);
        Assert.False(attempts.IsBlocked(person));
        Assert.False(attempts.Refuse(person));
    }

    [Fact]
    public void Refusals_older_than_ten_minutes_no_longer_count()
    {
        var clock = new ManualClock(Now);
        var attempts = new CodeAttempts(clock);
        var person = Guid.NewGuid();
        for (var refusal = 1; refusal < CodeAttempts.MaxRefusals; refusal++)
        {
            attempts.Refuse(person);
        }

        clock.Now += TimeSpan.FromMinutes(11);
        Assert.False(attempts.Refuse(person));
    }

    [Fact]
    public void A_screen_is_online_for_90_seconds_after_a_sign_of_life_and_updating_until_it_confirms_the_revision()
    {
        var zone = new ZoneSummary(Guid.NewGuid(), "Défaut", IsDefault: true);
        var playlist = new PublishedPlaylistSummary(Guid.NewGuid(), "Bienvenue", 4);
        var snapshot = new ScreenDirectory.Snapshot([zone], [playlist], Now);
        var screen = new Screen { Name = "Accueil 1", TokenHash = "", ZoneId = Guid.NewGuid(), PlaylistId = playlist.Id };
        var revision = snapshot.RevisionOf(screen);

        Assert.Equal(ScreenState.Offline, snapshot.StateOf(screen, null));
        Assert.Equal(ScreenState.Offline, snapshot.StateOf(screen, new ScreenContact()));
        Assert.Equal(ScreenState.Online, snapshot.StateOf(screen, Contact(Now.AddSeconds(-89), revision)));
        Assert.Equal(ScreenState.Offline, snapshot.StateOf(screen, Contact(Now.AddSeconds(-90), revision)));
        Assert.Equal(ScreenState.Updating, snapshot.StateOf(screen, Contact(Now, ScreenRevision.Of("Accueil 1", playlist.Id, 3))));
        Assert.NotEqual(revision, ScreenRevision.Of("Accueil 2", playlist.Id, 4));
        Assert.NotEqual(revision, ScreenRevision.Of("Accueil 1", null, null));
        Assert.Equal(zone.Id, snapshot.ZoneOf(screen));
    }

    private static ScreenContact Contact(DateTimeOffset seen, string revision) => new() { LastSeenAt = seen, ConfirmedRevision = revision };

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
