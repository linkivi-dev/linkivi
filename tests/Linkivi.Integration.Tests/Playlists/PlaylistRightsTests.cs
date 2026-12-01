using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>Who changes and publishes (rule 12, « Droits »), what screens prevent (rule 11), what media a playlist holds (medias.md, rule 9).</summary>
public class PlaylistRightsTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task A_viewer_sees_a_playlist_but_cannot_change_or_publish_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade");
        var id = await CreateAsync(owner, "Bienvenue");
        await AddAsync(owner, id, await VersionAsync(host, horizon, id), images);
        var content = (await ItemsAsync(host, horizon, id))[0].Id;
        var viewer = await host.SignedInClientAsync(Paul);
        await SelectAsync(viewer, horizon);
        var version = await VersionAsync(host, horizon, id);

        var page = await PageAsync(viewer, $"/playlists/{id}");
        var dialog = await PageAsync(viewer, $"/playlists/{id}?content={content}");
        var create = await PostAsync(viewer, "/playlists?new=true", "new-playlist", ("Input.Name", "Hall"));
        var publish = await PublishAsync(viewer, id, version);
        var remove = await ActAsync(viewer, id, content, version, "remove");
        var duration = await DurationAsync(viewer, id, content, version, "0:30");

        Assert.Contains("Façade", page, StringComparison.Ordinal);
        Assert.DoesNotContain(">Publier<", page, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"apps\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"grip\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Input.Duration\"", dialog, StringComparison.Ordinal);
        Assert.All(new[] { create, publish, remove, duration }, r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Single(await ItemsAsync(host, horizon, id));
        Assert.Null((await PlaylistAsync(host, horizon, id)).PublishedRevision);
    }

    [Fact]
    public async Task An_editor_publishes_only_when_every_screen_is_in_their_zones()
    {
        var screens = new FakeScreens();
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync()) { Services = s => s.AddSingleton<IPlaylistUsage>(screens) };
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Editor, accueil);
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade");
        var id = await CreateAsync(owner, "Bienvenue");
        await AddAsync(owner, id, await VersionAsync(host, horizon, id), images);
        screens.Show(id, "Accueil 1", accueil);
        screens.Show(id, "Siège 3", siege);
        var editor = await host.SignedInClientAsync(Paul);
        await SelectAsync(editor, horizon);

        var page = await PageAsync(editor, $"/playlists/{id}");
        var refused = await TextAsync(await PublishAsync(editor, id, await VersionAsync(host, horizon, id)));
        var ownerPage = await PageAsync(owner, $"/playlists/{id}");
        await PublishAsync(owner, id, await VersionAsync(host, horizon, id));
        var done = await PageAsync(owner, $"/playlists/{id}?done=Published");

        Assert.Contains("« Siège 3 » est hors de vos zones : un administrateur doit publier.", page, StringComparison.Ordinal);
        Assert.Contains("Un écran de cette liste est hors de vos zones : un administrateur doit publier.", refused, StringComparison.Ordinal);
        Assert.Contains("Publier sur 2 écrans", ownerPage, StringComparison.Ordinal);
        Assert.Contains("diffusée sur Accueil 1, Siège 3", ownerPage, StringComparison.Ordinal);
        Assert.Contains("Publiée sur 2 écrans.", done, StringComparison.Ordinal);
    }

    [Fact]
    public async Task P3_a_playlist_on_a_screen_names_it_and_stays_another_is_deleted()
    {
        var screens = new FakeScreens();
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync()) { Services = s => s.AddSingleton<IPlaylistUsage>(screens) };
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade");
        var shown = await CreateAsync(owner, "Bienvenue");
        var unused = await CreateAsync(owner, "Nouveautés");
        await AddAsync(owner, unused, await VersionAsync(host, horizon, unused), images);
        screens.Show(shown, "Accueil 1", Guid.NewGuid());

        var named = await PageAsync(owner, $"/playlists/{shown}?delete=true");
        var refused = await PostAsync(owner, $"/playlists/{shown}?delete=true", "delete-playlist");
        var confirm = await PageAsync(owner, $"/playlists/{unused}?delete=true");
        var deleted = await PostAsync(owner, $"/playlists/{unused}?delete=true", "delete-playlist");
        var list = await PageAsync(owner, "/playlists?done=Deleted");

        Assert.Contains("« Bienvenue » est diffusée", named, StringComparison.Ordinal);
        Assert.Contains("Choisissez d'abord une autre liste pour ces écrans : Accueil 1.", named, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("Supprimer « Nouveautés » ?", confirm, StringComparison.Ordinal);
        Assert.Equal("/playlists?done=Deleted", deleted.Headers.Location?.PathAndQuery);
        Assert.Contains("La liste a été supprimée.", list, StringComparison.Ordinal);
        Assert.Equal(["Bienvenue"], await InPlaylistsAsync(host, horizon, db => db.Playlists.Select(p => p.Name).ToListAsync(TestContext.Current.CancellationToken)));
        Assert.Empty(await InPlaylistsAsync(host, horizon, db => db.Items.ToListAsync(TestContext.Current.CancellationToken)));
        Assert.Empty(await InPlaylistsAsync(host, horizon, db => db.MediaLinks.ToListAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task A_media_stays_in_use_while_the_published_version_still_shows_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade", "Hall");
        var id = await CreateAsync(owner, "Bienvenue");
        await AddAsync(owner, id, await VersionAsync(host, horizon, id), images);
        await PublishAsync(owner, id, await VersionAsync(host, horizon, id));
        var facade = (await ItemsAsync(host, horizon, id))[0].Id;
        await ActAsync(owner, id, facade, await VersionAsync(host, horizon, id), "remove");

        var inUse = await PageAsync(owner, $"/media?delete={images[0]}");
        var details = await PageAsync(owner, $"/media?open={images[0]}");
        await PublishAsync(owner, id, await VersionAsync(host, horizon, id));
        var free = await PageAsync(owner, $"/media?delete={images[0]}");

        Assert.Contains("Retirez-la d'abord de ces listes : Bienvenue.", inUse, StringComparison.Ordinal);
        Assert.Contains("Bienvenue", details, StringComparison.Ordinal);
        Assert.Contains("Supprimer « Façade » ?", free, StringComparison.Ordinal);
    }
}
