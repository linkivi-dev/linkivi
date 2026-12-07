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
        var playlist = new PlaylistSummary(Guid.NewGuid(), "Bienvenue", 4, ToPublish: false);
        var snapshot = new ScreenDirectory.Snapshot([zone], [playlist], Now);
        var screen = Published(new Screen { Name = "Accueil 1", PublishedName = "", TokenHash = "", ZoneId = Guid.NewGuid(), PlaylistId = playlist.Id });
        var revision = snapshot.RevisionOf(screen);

        Assert.Equal(ScreenState.Offline, snapshot.StateOf(screen, null));
        Assert.Equal(ScreenState.Offline, snapshot.StateOf(screen, new ScreenContact()));
        Assert.Equal(ScreenState.Online, snapshot.StateOf(screen, Contact(Now.AddSeconds(-89), revision)));
        Assert.Equal(ScreenState.Offline, snapshot.StateOf(screen, Contact(Now.AddSeconds(-90), revision)));
        Assert.Equal(ScreenState.Updating, snapshot.StateOf(screen, Contact(Now, ScreenRevision.Of("Accueil 1", playlist.Id, 3, ScreenShape.Landscape))));
        Assert.NotEqual(revision, ScreenRevision.Of("Accueil 2", playlist.Id, 4, ScreenShape.Landscape));
        Assert.NotEqual(revision, ScreenRevision.Of("Accueil 1", null, null, ScreenShape.Landscape));
        Assert.Equal(zone.Id, snapshot.ZoneOf(screen));
    }

    [Theory]
    [InlineData(ScreenOrientation.Landscape, ScreenRotation.Clockwise, 0)]
    [InlineData(ScreenOrientation.Landscape, ScreenRotation.CounterClockwise, 0)]
    [InlineData(ScreenOrientation.Portrait, ScreenRotation.Clockwise, 90)]
    [InlineData(ScreenOrientation.Portrait, ScreenRotation.CounterClockwise, 270)]
    public void A_portrait_screen_turns_its_picture_a_quarter_turn_the_chosen_way(ScreenOrientation orientation, ScreenRotation rotation, int degrees) =>
        Assert.Equal(degrees, new ScreenShape(orientation, rotation).Degrees);

    [Fact]
    public void The_format_changes_the_revision_but_a_landscape_screen_keeps_the_revision_it_had_before_formats()
    {
        var playlist = Guid.NewGuid();
        var landscape = ScreenRevision.Of("Hall", playlist, 2, ScreenShape.Landscape);
        var right = ScreenRevision.Of("Hall", playlist, 2, new(ScreenOrientation.Portrait, ScreenRotation.Clockwise));
        var left = ScreenRevision.Of("Hall", playlist, 2, new(ScreenOrientation.Portrait, ScreenRotation.CounterClockwise));

        Assert.Equal(landscape, ScreenRevision.Of("Hall", playlist, 2, new(ScreenOrientation.Landscape, ScreenRotation.CounterClockwise)));
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"Hall\n{playlist:N}\n2")))[..16], landscape);
        Assert.Equal(3, new[] { landscape, right, left }.Distinct().Count());
    }

    [Fact]
    public void Publier_has_something_to_do_when_the_name_playlist_or_format_changed_or_when_the_playlist_changed()
    {
        var shown = new PlaylistSummary(Guid.NewGuid(), "Bienvenue", 2, ToPublish: false);
        var changed = new PlaylistSummary(Guid.NewGuid(), "Planning", 1, ToPublish: true);
        var snapshot = new ScreenDirectory.Snapshot([], [shown, changed], Now);
        Screen Showing(Guid playlist) => Published(new Screen { Name = "Hall", PublishedName = "", TokenHash = "", PlaylistId = playlist });

        var published = Showing(shown.Id);
        var renamed = Showing(shown.Id);
        renamed.Name = "Hall 2";
        var moved = Showing(shown.Id);
        moved.ZoneId = Guid.NewGuid();
        var turned = Showing(shown.Id);
        turned.Orientation = ScreenOrientation.Portrait;
        var turnedWhileLandscape = Showing(shown.Id);
        turnedWhileLandscape.Rotation = ScreenRotation.CounterClockwise;
        var other = Showing(shown.Id);
        other.PlaylistId = null;

        Assert.False(snapshot.IsPending(published));
        Assert.True(snapshot.IsPending(renamed));
        Assert.False(snapshot.IsPending(moved));
        Assert.True(snapshot.IsPending(turned));
        Assert.False(snapshot.IsPending(turnedWhileLandscape));
        Assert.True(snapshot.IsPending(other));
        Assert.True(snapshot.IsPending(Showing(changed.Id)));
        Assert.Equal(snapshot.RevisionOf(published), snapshot.RevisionOf(renamed));
    }

    private static Screen Published(Screen screen)
    {
        screen.Publish("", "", false);
        return screen;
    }

    private static ScreenContact Contact(DateTimeOffset seen, string revision) => new() { LastSeenAt = seen, ConfirmedRevision = revision };

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
