using Linkivi.Integration.Tests.Accounts;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>Parcours P1 and P2 of listes.md: build a playlist, publish it, change it, publish again.</summary>
public class PlaylistPublishTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task P1_a_playlist_is_created_filled_timed_and_published()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade", "Hall");
        var (facade, hall) = (images[0], images[1]);

        var id = await CreateAsync(owner, "  Bienvenue ");
        var added = await AddAsync(owner, id, await VersionAsync(host, horizon, id), facade, hall);
        var items = await ItemsAsync(host, horizon, id);
        var timed = await DurationAsync(owner, id, items[1].Id, await VersionAsync(host, horizon, id), "20");
        var draft = await PageAsync(owner, $"/playlists/{id}");
        var published = await PublishAsync(owner, id, await VersionAsync(host, horizon, id));
        var after = await PageAsync(owner, $"/playlists/{id}?done=Published");
        var list = await PageAsync(owner, "/playlists");
        var playlist = await PlaylistAsync(host, horizon, id);

        Assert.Equal("Bienvenue", playlist.Name);
        Assert.Equal($"/playlists/{id}", added.Headers.Location?.PathAndQuery);
        Assert.Equal([facade, hall], items.Select(MediaOf));
        Assert.Equal([10, 10], items.Select(i => i.DurationSeconds));
        Assert.Equal($"/playlists/{id}", timed.Headers.Location?.PathAndQuery);
        Assert.Contains("Jamais publiée", draft, StringComparison.Ordinal);
        Assert.Contains("2 contenus · boucle de 30 s · diffusée sur aucun écran", draft, StringComparison.Ordinal);
        Assert.Contains("dès 0:10", draft, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?done=Published", published.Headers.Location?.PathAndQuery);
        Assert.Contains("Publiée. Aucun écran ne diffuse encore cette liste.", after, StringComparison.Ordinal);
        Assert.Contains("Rien à publier.", after, StringComparison.Ordinal);
        Assert.Contains("2 contenus · boucle de 30 s · aucun écran", list, StringComparison.Ordinal);
        Assert.Contains($"/media/{facade}/thumbnail", list, StringComparison.Ordinal);
        Assert.Equal([(facade, 10), (hall, 20)], Applications.Deserialize(playlist.PublishedContent).Select(p => (Applications.MediaOf(p.Application, p.Settings)!.Value, p.DurationSeconds)));
        Assert.NotNull(playlist.PublishedAt);
    }

    [Fact]
    public async Task P2_a_change_waits_in_the_draft_until_it_is_published()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade", "Hall");
        var id = await CreateAsync(owner, "Bienvenue");
        await AddAsync(owner, id, await VersionAsync(host, horizon, id), images);
        await PublishAsync(owner, id, await VersionAsync(host, horizon, id));
        var hall = (await ItemsAsync(host, horizon, id))[1];

        var moved = await MoveAsync(owner, id, hall.Id, await VersionAsync(host, horizon, id), 0);
        var draft = await PageAsync(owner, $"/playlists/{id}");
        var stillPublished = Applications.Deserialize((await PlaylistAsync(host, horizon, id)).PublishedContent);
        await PublishAsync(owner, id, await VersionAsync(host, horizon, id));
        var republished = Applications.Deserialize((await PlaylistAsync(host, horizon, id)).PublishedContent);

        Assert.Equal($"/playlists/{id}", moved.Headers.Location?.PathAndQuery);
        Assert.Equal([images[1], images[0]], (await ItemsAsync(host, horizon, id)).Select(MediaOf));
        Assert.Contains("Modifications à publier", draft, StringComparison.Ordinal);
        Assert.Equal(images, stillPublished.Select(p => Applications.MediaOf(p.Application, p.Settings)!.Value));
        Assert.Equal([images[1], images[0]], republished.Select(p => Applications.MediaOf(p.Application, p.Settings)!.Value));
    }

    [Fact]
    public async Task Wrong_names_durations_choices_and_stale_pages_are_refused_and_nothing_is_saved()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade");
        var id = await CreateAsync(owner, "Bienvenue");
        var stale = await VersionAsync(host, horizon, id);

        var noName = await TextAsync(await PostAsync(owner, "/playlists?new=true", "new-playlist", ("Input.Name", " ")));
        var longName = await TextAsync(await PostAsync(owner, "/playlists?new=true", "new-playlist", ("Input.Name", new string('a', 61))));
        var empty = await TextAsync(await PublishAsync(owner, id, stale));
        var nothing = await TextAsync(await AddAsync(owner, id, stale));
        await AddAsync(owner, id, stale, images);
        var changed = await TextAsync(await AddAsync(owner, id, stale, images));
        var content = (await ItemsAsync(host, horizon, id))[0].Id;
        var current = await VersionAsync(host, horizon, id);
        var zero = await TextAsync(await DurationAsync(owner, id, content, current, "0:00"));
        var tooLong = await TextAsync(await DurationAsync(owner, id, content, current, "60:01"));
        var unreadable = await TextAsync(await DurationAsync(owner, id, content, current, "1:75"));
        await PublishAsync(owner, id, current);
        var again = await TextAsync(await PublishAsync(owner, id, await VersionAsync(host, horizon, id)));

        Assert.Contains("Indiquez un nom.", noName, StringComparison.Ordinal);
        Assert.Contains("60 caractères au plus.", longName, StringComparison.Ordinal);
        Assert.Contains("Ajoutez au moins un contenu.", empty, StringComparison.Ordinal);
        Assert.Contains("Cochez au moins une image.", nothing, StringComparison.Ordinal);
        Assert.Contains("Cette liste a changé, rechargez la page.", changed, StringComparison.Ordinal);
        Assert.Contains("La durée va de 1 seconde à 60 minutes ; une vidéo dure au plus toute sa longueur.", zero, StringComparison.Ordinal);
        Assert.Contains("La durée va de 1 seconde à 60 minutes ; une vidéo dure au plus toute sa longueur.", tooLong, StringComparison.Ordinal);
        Assert.Contains("La durée va de 1 seconde à 60 minutes ; une vidéo dure au plus toute sa longueur.", unreadable, StringComparison.Ordinal);
        Assert.Contains("value=\"1:75\"", unreadable, StringComparison.Ordinal);
        Assert.Contains("Rien à publier.", again, StringComparison.Ordinal);
        Assert.Equal([10], (await ItemsAsync(host, horizon, id)).Select(i => i.DurationSeconds));
        Assert.Single(await InPlaylistsAsync(host, horizon, db => db.Playlists.ToListAsync(TestContext.Current.CancellationToken)));
    }
}
