using Linkivi.Integration.Tests.Accounts;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>Rule 2 of listes.md: the duration of an image is changed in its row; « dès » shows only after the first second.</summary>
public class PlaylistRowDurationTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task The_duration_of_an_image_is_changed_in_its_row()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade", "Hall");
        var id = await CreateAsync(owner, "Bienvenue");
        await AddAsync(owner, id, await VersionAsync(host, horizon, id), images);
        var hall = (await ItemsAsync(host, horizon, id))[1];

        var draft = await PageAsync(owner, $"/playlists/{id}");
        var saved = await RowDurationAsync(owner, id, hall.Id, await VersionAsync(host, horizon, id), "0:25");
        var refused = await RowDurationAsync(owner, id, hall.Id, await VersionAsync(host, horizon, id), "0:00");
        var unknown = await PostAsync(owner, $"/playlists/{id}", $"content-{hall.Id}", ("Input.Version", await VersionAsync(host, horizon, id)), ("act", "other"));
        var items = await ItemsAsync(host, horizon, id);

        Assert.DoesNotContain("dès 0:00", draft, StringComparison.Ordinal);
        Assert.Contains("dès 0:10", draft, StringComparison.Ordinal);
        Assert.Contains("Durée de Hall", draft, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?done=Saved", saved.Headers.Location?.PathAndQuery);
        Assert.Contains("La durée va de 1 seconde à 60 minutes.", await TextAsync(refused), StringComparison.Ordinal);
        Assert.NotEqual(System.Net.HttpStatusCode.Redirect, unknown.StatusCode);
        Assert.Equal([10, 25], items.Select(i => i.DurationSeconds));
    }
}
