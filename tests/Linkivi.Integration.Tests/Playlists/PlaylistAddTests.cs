using Linkivi.Integration.Tests.Accounts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>Rules 3 and 4 of listes.md, rule 1 of applications.md: one image added at a place, the import of the add window, and a row dragged elsewhere.</summary>
public class PlaylistAddTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task An_image_dropped_at_a_place_is_added_there_with_the_default_duration()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade", "Hall", "Parvis", "Équipe");
        var id = await CreateAsync(owner, "Bienvenue");
        await AddAsync(owner, id, await VersionAsync(host, horizon, id), images[0], images[1]);

        var window = await PageAsync(owner, $"/playlists/{id}?add=image&at=2");
        var added = await AddAtAsync(owner, id, await VersionAsync(host, horizon, id), 2, images[3]);
        var beyond = await PageAsync(owner, $"/playlists/{id}?add=image&at=9");
        var items = await ItemsAsync(host, horizon, id);

        Assert.Contains("Ajoutée en position 2, 10 s.", window, StringComparison.Ordinal);
        Assert.Contains("type=\"radio\" name=\"MediaId\"", window, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?done=Added", added.Headers.Location?.PathAndQuery);
        Assert.Equal([images[0], images[3], images[1]], items.Select(MediaOf));
        Assert.Equal(10, items[1].DurationSeconds);
        Assert.Contains("Ajoutée à la fin de la liste", beyond, StringComparison.Ordinal);
        Assert.Contains("Contenu ajouté", await PageAsync(owner, $"/playlists/{id}?done=Added"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_content_dragged_elsewhere_takes_that_place_in_the_draft()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade", "Hall", "Parvis");
        var id = await CreateAsync(owner, "Bienvenue");
        await AddAsync(owner, id, await VersionAsync(host, horizon, id), images);
        var first = (await ItemsAsync(host, horizon, id))[0];

        var moved = await MoveAsync(owner, id, first.Id, await VersionAsync(host, horizon, id), 2);
        var afterMove = (await ItemsAsync(host, horizon, id)).Select(MediaOf).ToList();
        var stale = await MoveAsync(owner, id, first.Id, "0", 0);

        Assert.Equal($"/playlists/{id}", moved.Headers.Location?.PathAndQuery);
        Assert.Equal([images[1], images[2], images[0]], afterMove);
        Assert.NotEqual($"/playlists/{id}", stale.Headers.Location?.PathAndQuery);
        Assert.Equal(afterMove, (await ItemsAsync(host, horizon, id)).Select(MediaOf));
    }

    [Fact]
    public async Task A_file_imported_from_the_add_window_joins_the_library_and_becomes_the_choice_even_when_a_search_hid_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var hall = (await ImagesAsync(host, owner, horizon, "Hall"))[0];
        var id = await CreateAsync(owner, "Bienvenue");

        var shown = await TextAsync(await ImportInPickerAsync(owner, "Hall", id, ("Parvis.png", Png(16, 10)), ("notes.txt", "texte"u8.ToArray())));
        var parvis = await InMediaAsync(host, horizon, db => db.Items.Where(i => i.Name == "Parvis").Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));

        Assert.Contains("notes.txt", shown, StringComparison.Ordinal);
        Assert.Contains("2 images", shown, StringComparison.Ordinal);
        Assert.Contains($"name=\"MediaId\" value=\"{parvis}\" checked", shown, StringComparison.Ordinal);
        Assert.DoesNotContain($"name=\"MediaId\" value=\"{hall}\" checked", shown, StringComparison.Ordinal);
    }
}
