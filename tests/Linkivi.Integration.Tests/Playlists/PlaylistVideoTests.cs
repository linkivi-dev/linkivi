using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>
/// The Video application (applications.md, rules 1, 4, 7, 10 and parcours P2; listes.md, rules 2 and 3): one converted
/// video, its extract played again, its sound, another video in its place, and what the screens receive.
/// </summary>
public class PlaylistVideoTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task P2_a_video_is_added_whole_then_cut_repeated_and_heard_and_reaches_the_screens()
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
        var added = await PostAsync(owner, $"/playlists/{id}?add=video", "add-images", ("Input.Version", await VersionAsync(host, horizon, id)), ("MediaId", ids["Visite"].ToString()));
        var content = (await ItemsAsync(host, horizon, id)).Single();
        var tooLong = await TextAsync(await SettingsAsync(owner, id, content.Id, await VersionAsync(host, horizon, id), ("Start", "0:00"), ("End", "0:44"), ("Plays", "1")));
        var saved = await SettingsAsync(owner, id, content.Id, await VersionAsync(host, horizon, id),
            ("Start", "0:05"), ("End", "0:20"), ("Plays", "2"), ("Sound", "on"), ("Volume", "60"), ("Fit", "fill"), ("FocusX", "20"), ("FocusY", "70"));
        var timed = (await ItemsAsync(host, horizon, id)).Single();
        var row = await PageAsync(owner, $"/playlists/{id}");
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        var state = await StateAsync(Device(host, token));

        Assert.Contains("Visite", window, StringComparison.Ordinal);
        Assert.DoesNotContain("Longue", window, StringComparison.Ordinal);
        Assert.DoesNotContain("Façade", window, StringComparison.Ordinal);
        Assert.Contains("Ajouter cette vidéo", window, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?done=Added", added.Headers.Location?.PathAndQuery);
        Assert.Equal(("video", 43, ids["Visite"]), (content.Application, content.DurationSeconds, MediaOf(content)));
        Assert.Contains("La fin doit venir au moins 1 s après le début, et au plus à la fin de la vidéo (0:43).", tooLong, StringComparison.Ordinal);
        Assert.Contains("value=\"0:44\"", tooLong, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?done=Saved", saved.Headers.Location?.PathAndQuery);
        Assert.Equal(30, timed.DurationSeconds);
        Assert.Contains("0:05 → 0:20", row, StringComparison.Ordinal);
        Assert.Contains("× 2", row, StringComparison.Ordinal);
        Assert.Contains("Son 60 %", row, StringComparison.Ordinal);
        Assert.Contains("Remplir", row, StringComparison.Ordinal);
        Assert.Contains("0:30", row, StringComparison.Ordinal);
        var shown = Assert.Single(state.Images);
        Assert.Equal(($"/api/player/v1/media/{ids["Visite"]}", 30, true), (shown.Url, shown.DurationSeconds, shown.Video));
        Assert.Equal((5, (int?)20, 60, "fill", 20, 70), (shown.Start, shown.End, shown.Volume, shown.Fit, shown.FocusX, shown.FocusY));
    }

    [Fact]
    public async Task Another_video_in_its_place_keeps_the_settings_and_plays_whole_again()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ImportAsync(owner, ("Visite.mp4", FakeVideo("duration=42.3")), ("Hall.mp4", FakeVideo("duration=12")));
        var ids = await InMediaAsync(host, horizon, db => db.Items.ToDictionaryAsync(i => i.Name, i => i.Id, TestContext.Current.CancellationToken));
        await ConvertedAsync(host, horizon, ids["Visite"]);
        await ConvertedAsync(host, horizon, ids["Hall"]);
        var id = await CreateAsync(owner, "Bienvenue");
        await PostAsync(owner, $"/playlists/{id}?add=video", "add-images", ("Input.Version", await VersionAsync(host, horizon, id)), ("MediaId", ids["Visite"].ToString()));
        var content = (await ItemsAsync(host, horizon, id)).Single().Id;
        await SettingsAsync(owner, id, content, await VersionAsync(host, horizon, id), ("Start", "0:05"), ("End", "0:20"), ("Plays", "2"), ("Sound", "on"), ("Volume", "60"), ("Name", "Accueil"));

        var window = await PageAsync(owner, $"/playlists/{id}?content={content}&change=true");
        var changed = await ChangeMediaAsync(owner, id, content, await VersionAsync(host, horizon, id), ids["Hall"]);
        var item = (await ItemsAsync(host, horizon, id)).Single();
        var page = await PageAsync(owner, $"/playlists/{id}");

        Assert.Contains("Utiliser cette vidéo", window, StringComparison.Ordinal);
        Assert.Contains($"name=\"MediaId\" value=\"{ids["Visite"]}\" checked", window, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?content={content}", changed.Headers.Location?.PathAndQuery);
        Assert.Equal((content, ids["Hall"], 24), (item.Id, MediaOf(item), item.DurationSeconds));
        Assert.Contains("Accueil", page, StringComparison.Ordinal);
        Assert.Contains("Son 60 %", page, StringComparison.Ordinal);
        Assert.DoesNotContain("→", page, StringComparison.Ordinal);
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
        Assert.DoesNotContain("Nouvelle 1", window, StringComparison.Ordinal);
    }
}
