using Linkivi.Screens.Updates;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>What the versions of the players bring (ecrans.md, rule 64).</summary>
public class ReleaseNotesTests
{
    private static readonly HashSet<string> Both = [OfferedPlayers.Android, OfferedPlayers.RaspberryPi];

    [Fact]
    public void Every_note_is_in_both_languages_the_latest_first_and_only_the_first_has_no_number_yet()
    {
        Assert.All(ReleaseNotes.All.SelectMany(r => r.Better.Concat(r.Fixed)), n =>
        {
            Assert.False(string.IsNullOrWhiteSpace(n.Fr) || string.IsNullOrWhiteSpace(n.En));
            Assert.True(n.Player is null || Both.Contains(n.Player));
        });
        Assert.All(ReleaseNotes.All.Skip(1), r => Assert.NotNull(r.Version));
        var numbered = ReleaseNotes.All.Where(r => r.Version is not null).Select(r => Version.Parse(r.Version!)).ToList();
        Assert.Equal(numbered.OrderByDescending(v => v), numbered);
    }

    [Fact]
    public void The_notes_without_a_number_are_those_of_a_later_version_only()
    {
        var known = ReleaseNotes.All.First(r => r.Version is not null).Version!;

        var now = ReleaseNotes.For(known, Both);
        var later = ReleaseNotes.For("9.0.1", Both);

        Assert.Equal(known, now[0].Version);
        Assert.DoesNotContain(now.Skip(1), r => r.Version == known);
        Assert.All(now.Skip(1), r => Assert.False(OfferedPlayers.IsLater(r.Version, known)));
        if (ReleaseNotes.All[0].Version is null)
        {
            Assert.Equal("9.0.1", later[0].Version);
            Assert.Equal(known, later[1].Version);
        }
    }

    [Fact]
    public void Only_what_concerns_the_players_of_the_client_is_said()
    {
        var releases = ReleaseNotes.For("9.0.1", new HashSet<string> { OfferedPlayers.RaspberryPi });
        var notes = releases.SelectMany(r => r.Better.Concat(r.Fixed)).ToList();

        Assert.NotEmpty(notes);
        Assert.DoesNotContain(notes, n => n.Player == OfferedPlayers.Android);
        Assert.Empty(ReleaseNotes.For("9.0.1", new HashSet<string>()));
    }

    [Fact]
    public void A_version_has_its_day_whatever_players_its_notes_concern()
    {
        Assert.All(ReleaseNotes.All.Where(r => r.Version is not null), r => Assert.Equal(r.Date, ReleaseNotes.DateOf(r.Version!)));
        Assert.Equal(ReleaseNotes.All[0].Version is null ? ReleaseNotes.All[0].Date : null, ReleaseNotes.DateOf("9.0.1"));
        Assert.Null(ReleaseNotes.DateOf("0.1"));
    }

    [Theory]
    [InlineData("1.0.478", "1.0.457", true)]
    [InlineData("1.0.1000", "1.0.999", true)]
    [InlineData("1.0.457", "1.0.457", false)]
    [InlineData("1.0.457", "1.0.478", false)]
    [InlineData("1.0.478", null, false)]
    [InlineData(null, "1.0.457", false)]
    [InlineData("nouveau", "1.0.457", false)]
    public void A_version_is_later_number_by_number(string? version, string? than, bool later) =>
        Assert.Equal(later, OfferedPlayers.IsLater(version, than));
}
