using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>The Video application (listes.md, rules 2 and 3): a converted video, for its whole length at most, played by the screens.</summary>
public class PlaylistVideoTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_converted_video_lasts_its_whole_length_can_be_shortened_and_reaches_the_screens()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        await ImportAsync(owner, ("Visite.mp4", FakeVideo("duration=42.3")), ("Longue.mp4", FakeVideo("wait=4000")), ("Façade.png", Png(64, 40)));
        var ids = await InMediaAsync(host, horizon, db => db.Items.ToDictionaryAsync(i => i.Name, i => i.Id, TestContext.Current.CancellationToken));
        await ConvertedAsync(host, horizon, ids["Visite"]);
        var id = await CreateAsync(owner, "Bienvenue");

        var window = await PageAsync(owner, $"/playlists/{id}?add=video");
        var added = await PostAsync(owner, $"/playlists/{id}?add=video", "add-images",
            ("Input.Version", await VersionAsync(host, horizon, id)), ("MediaIds", ids["Longue"].ToString()), ("MediaIds", ids["Visite"].ToString()), ("MediaIds", ids["Façade"].ToString()));
        var content = (await ItemsAsync(host, horizon, id)).Single();
        var tooLong = await TextAsync(await DurationAsync(owner, id, content.Id, await VersionAsync(host, horizon, id), "0:44"));
        var shortened = await DurationAsync(owner, id, content.Id, await VersionAsync(host, horizon, id), "0:30");
        var row = await PageAsync(owner, $"/playlists/{id}");
        await PublishAsync(owner, id, await VersionAsync(host, horizon, id));
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        var state = await StateAsync(Device(host, token));

        Assert.Contains("Visite", window, StringComparison.Ordinal);
        Assert.DoesNotContain("Longue", window, StringComparison.Ordinal);
        Assert.DoesNotContain("Façade", window, StringComparison.Ordinal);
        Assert.Contains("Ajouter des vidéos", window, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}", added.Headers.Location?.PathAndQuery);
        Assert.Equal(("video", 43, ids["Visite"]), (content.Application, content.DurationSeconds, MediaOf(content)));
        Assert.Contains("une vidéo dure au plus toute sa longueur", tooLong, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}", shortened.Headers.Location?.PathAndQuery);
        Assert.Contains("Vidéo", row, StringComparison.Ordinal);
        Assert.Contains("0:30", row, StringComparison.Ordinal);
        var shown = Assert.Single(state.Images);
        Assert.Equal(($"/api/player/v1/media/{ids["Visite"]}", 30, true), (shown.Url, shown.DurationSeconds, shown.Video));
    }

    [Fact]
    public async Task A_ready_video_stays_in_the_window_behind_many_newer_videos_still_converted()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ImportAsync(owner, ("Visite.mp4", FakeVideo("duration=42.3")));
        var ready = await InMediaAsync(host, horizon, db => db.Items.SingleAsync(TestContext.Current.CancellationToken));
        await ConvertedAsync(host, horizon, ready.Id);
        await InMediaAsync(host, horizon, db =>
        {
            db.Items.AddRange(Enumerable.Range(1, 130).Select(n => new MediaItem
            {
                Id = Guid.NewGuid(),
                OrganizationId = horizon,
                Name = $"Nouvelle {n}",
                Kind = MediaKind.Video,
                State = MediaState.Converting,
                ContentType = "video/mp4",
                Extension = ".mp4",
                Width = 1920,
                Height = 1080,
                CreatedAt = ready.CreatedAt.AddMinutes(n),
                CreatedBy = ready.CreatedBy,
            }));
            return db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        var id = await CreateAsync(owner, "Bienvenue");

        var window = await PageAsync(owner, $"/playlists/{id}?add=video");

        Assert.Contains("Visite", window, StringComparison.Ordinal);
        Assert.DoesNotContain("Nouvelle", window, StringComparison.Ordinal);
    }
}
