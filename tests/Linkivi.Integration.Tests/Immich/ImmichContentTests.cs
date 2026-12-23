using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Billing;
using Linkivi.Immich;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Playlists;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OfferLimitSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Immich;

/// <summary>
/// The « Album Immich » content (applications.md, rules 108 to 117; ADR 0039), with the fake Immich: an album added to a list is copied in the
/// background, its window keeps the settings, « Mettre à jour depuis Immich » keeps the items already copied, « Mise à jour automatique » follows
/// an album changed in Immich and the list waits for « Publier ».
/// </summary>
public class ImmichContentTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Teams = "00000004-0000-4000-8000-0000ffffffff";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_album_added_to_a_list_is_copied_and_plays_its_photos_and_videos_mixed()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ReadyAsync(owner);
        var id = await CreateAsync(owner, "Accueil");

        var picker = await PageAsync(owner, $"/playlists/{id}?add=immich");
        using var added = await AddAlbumAsync(owner, id, await VersionAsync(host, horizon, id), Teams);
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        var settings = await CopiedAsync(host, horizon, id);
        var copied = Assert.Single(await ItemsAsync(host, horizon, id));
        var row = await PageAsync(owner, $"/playlists/{id}");
        var window = await PageAsync(owner, $"/playlists/{id}?content={item.Id}");
        var draft = await DraftAsync(host, horizon, id);

        Assert.Contains("Équipes", picker, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?content={item.Id}", added.Headers.Location?.PathAndQuery);
        Assert.Equal((Teams, "Équipes", 8, 2, 6), (settings.AlbumId, settings.AlbumName, settings.Items.Count, settings.Videos, settings.Photos));
        Assert.Equal(6 * 10 + 2 * 12, copied.DurationSeconds);
        Assert.Contains("8 éléments", row, StringComparison.Ordinal);
        Assert.Contains("Mettre à jour depuis Immich", window, StringComparison.Ordinal);
        Assert.Equal(8, draft.Count);
        Assert.Equal(2, draft.Count(c => c.Application == PublishedContent.Video));
        Assert.All(draft.Where(c => c.Application == PublishedContent.Image), c => Assert.Equal(10, c.DurationSeconds));
        Assert.Equal(settings.Items.Select(i => (Guid?)i.MediaId), draft.Select(c => c.MediaId));
    }

    [Fact]
    public async Task The_videos_too_long_for_the_offer_are_left_out_and_the_window_says_so()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await OnPlanAsync(host, horizon, Plan.Essential);
        await LimitsAsync(host, horizon, essential: new PlanLimits(500, 0, 20));
        var owner = await host.SignedInClientAsync(Owner);
        await ReadyAsync(owner);
        var id = await CreateAsync(owner, "Accueil");

        using var _ = await AddAlbumAsync(owner, id, await VersionAsync(host, horizon, id), Teams);
        var settings = await CopiedAsync(host, horizon, id);
        var window = await PageAsync(owner, $"/playlists/{id}?content={Assert.Single(await ItemsAsync(host, horizon, id)).Id}");

        Assert.Equal((6, 0), (settings.Photos, settings.Videos));
        Assert.Contains("6 éléments copiés sur 8.", window, StringComparison.Ordinal);
        Assert.Contains("dure 0:12", window, StringComparison.Ordinal);
        Assert.Contains("Passer à Pro", window, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_window_keeps_the_ticked_items_and_an_update_keeps_the_items_already_copied()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ReadyAsync(owner);
        var id = await CreateAsync(owner, "Accueil");
        using var _ = await AddAlbumAsync(owner, id, await VersionAsync(host, horizon, id), Teams);
        var before = await CopiedAsync(host, horizon, id);
        var content = Assert.Single(await ItemsAsync(host, horizon, id)).Id;
        var ticked = before.Items.Skip(2).Select(i => ("Checked", i.ItemId)).ToArray();
        var listed = before.Items.Select(i => ("Listed", i.ItemId)).ToArray();

        var none = await TextAsync(await WindowAsync(owner, id, content, await VersionAsync(host, horizon, id),
            [("act", "save"), ("Choice", "recent"), ("Count", "50"), ("Seconds", "0:10"), ("Strip", "on"), .. listed]));
        using var saved = await WindowAsync(owner, id, content, await VersionAsync(host, horizon, id),
            [("act", "save"), ("Choice", "recent"), ("Count", "50"), ("Seconds", "0:05"), ("Transition", "slide"), ("TransitionSpeed", "slow"), ("Name", "Nos équipes"), ("Strip", "on"), .. listed, .. ticked]);
        var kept = Assert.Single(await ItemsAsync(host, horizon, id));
        var keptSettings = Applications.ReadImmich(kept.Application, kept.Settings)!;
        var row = await PageAsync(owner, $"/playlists/{id}");
        var draft = await DraftAsync(host, horizon, id);
        var window = await PageAsync(owner, $"/playlists/{id}?content={content}");
        using var update = await WindowAsync(owner, id, content, await VersionAsync(host, horizon, id),
            ("act", "update"), ("Choice", "recent"), ("Count", "3"), ("Seconds", "0:05"));
        var after = await CopiedAsync(host, horizon, id, before.CopiedAt);

        Assert.Contains("Gardez au moins un élément.", none, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?done=Saved", saved.Headers.Location?.PathAndQuery);
        Assert.Equal(("Nos équipes", 5, 6), (keptSettings.Name, keptSettings.SecondsPerPhoto, keptSettings.Played.Count));
        Assert.Contains("Glisser · lent", row, StringComparison.Ordinal);
        Assert.All(draft, c => Assert.Equal(("slide", "slow"), (c.Transition, c.TransitionSpeed)));
        Assert.Contains("type=\"radio\" name=\"Transition\" value=\"slide\" checked", window, StringComparison.Ordinal);
        Assert.Equal(keptSettings.Played.Sum(i => i.Video ? 12 : 5), kept.DurationSeconds);
        Assert.Equal($"/playlists/{id}?content={content}", update.Headers.Location?.PathAndQuery);
        Assert.Equal(3, after.Items.Count);
        Assert.Null(after.UpdateId);
        Assert.Equal(before.Items.Take(3).Select(i => (i.ItemId, i.MediaId)), after.Items.Select(i => (i.ItemId, i.MediaId)));
    }

    [Fact]
    public async Task An_item_copied_after_the_window_was_opened_keeps_its_tick_and_the_copy_is_followed()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ReadyAsync(owner);
        var id = await CreateAsync(owner, "Accueil");
        using var _ = await AddAlbumAsync(owner, id, await VersionAsync(host, horizon, id), Teams);
        var settings = await CopiedAsync(host, horizon, id);
        var content = Assert.Single(await ItemsAsync(host, horizon, id)).Id;
        var seen = settings.Items.Take(3).ToList();

        using var saved = await WindowAsync(owner, id, content, await VersionAsync(host, horizon, id),
            [("act", "save"), ("Choice", "recent"), ("Count", "50"), ("Seconds", "0:10"), ("Strip", "on"),
             .. seen.Select(i => ("Listed", i.ItemId)), ("Checked", seen[0].ItemId), ("Checked", seen[2].ItemId)]);
        var after = Applications.ReadImmich(Applications.Immich, Assert.Single(await ItemsAsync(host, horizon, id)).Settings)!;
        using var progress = await owner.GetAsync(new Uri($"/immich/copies/{settings.CopyId}", UriKind.Relative), Ct);
        var json = await progress.Content.ReadAsStringAsync(Ct);
        using var unknown = await owner.GetAsync(new Uri($"/immich/copies/{Guid.NewGuid()}", UriKind.Relative), Ct);

        Assert.Equal([seen[1].ItemId], after.Unchecked);
        Assert.Equal(7, after.Played.Count);
        Assert.Equal("""{"state":"done","done":8,"total":8}""", json);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task An_album_changed_in_Immich_is_copied_again_on_its_own_and_the_list_waits_for_publish()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ReadyAsync(owner);
        var id = await CreateAsync(owner, "Accueil");
        using var _ = await AddAlbumAsync(owner, id, await VersionAsync(host, horizon, id), Teams);
        var before = await CopiedAsync(host, horizon, id);
        await PublishAsync(host, horizon, id);

        await RunAsync(host);
        var unchanged = await InImmichAsync(host, horizon, db => db.Copies.CountAsync(Ct));
        await ChangeAsync(host, horizon, id, s => s with { AlbumChangedAt = s.AlbumChangedAt!.Value.AddDays(-1) });
        await RunAsync(host);
        var after = await CopiedAsync(host, horizon, id, before.CopiedAt);
        var playlist = await PlaylistAsync(host, horizon, id);
        await ChangeAsync(host, horizon, id, s => s with { AlbumId = "0000ffff-0000-4000-8000-0000ffffffff" });
        await RunAsync(host);
        var gone = Applications.ReadImmich(Applications.Immich, Assert.Single(await ItemsAsync(host, horizon, id)).Settings)!;
        var row = await PageAsync(owner, $"/playlists/{id}");

        Assert.Equal(1, unchanged);
        Assert.True(after.AutoUpdated);
        Assert.Equal(before.Items.Select(i => i.MediaId), after.Items.Select(i => i.MediaId));
        Assert.NotEqual(playlist.PublishedRevision, playlist.DraftRevision);
        Assert.True(gone.AlbumGone);
        Assert.Contains("Album introuvable dans Immich", row, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Turned_off_in_the_settings_a_changed_album_is_not_copied_again()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ReadyAsync(owner);
        var id = await CreateAsync(owner, "Accueil");
        using var _ = await AddAlbumAsync(owner, id, await VersionAsync(host, horizon, id), Teams);
        await CopiedAsync(host, horizon, id);

        using var off = await PostAsync(owner, "/settings/apps", "apps", ("immich-auto", "off"));
        await ChangeAsync(host, horizon, id, s => s with { AlbumChangedAt = s.AlbumChangedAt!.Value.AddDays(-1) });
        var followed = await RunAsync(host);

        Assert.Equal(0, followed);
        Assert.Equal(1, await InImmichAsync(host, horizon, db => db.Copies.CountAsync(Ct)));
    }

    /// <summary>Immich installed and the company's server connected by <paramref name="client"/>.</summary>
    internal static async Task ReadyAsync(HttpClient client)
    {
        using var _ = await ImmichAccountTests.InstallAsync(client);
        using var __ = await ImmichAccountTests.SubmitAsync(client, "https://photos.horizon-sa.ch", "secret-key-Qx7d", "connect");
    }

    /// <summary>« Ajouter l'album » in the add window of the list, « Les plus récents » 50 unless said.</summary>
    internal static Task<HttpResponseMessage> AddAlbumAsync(HttpClient client, Guid playlist, string version, string album, string choice = "recent", string count = "50") =>
        PostAsync(client, $"/playlists/{playlist}?add=immich", "add-immich", ("Input.Version", version), ("AlbumId", album), ("Choice", choice), ("Count", count));

    private static Task<HttpResponseMessage> WindowAsync(HttpClient client, Guid playlist, Guid content, string version, params (string Key, string Value)[] fields) =>
        PostAsync(client, $"/playlists/{playlist}?content={content}", "immich-content", [("Input.Version", version), .. fields]);

    /// <summary>The settings of the list's single content once its copy, first one or update, is joined (10 seconds at most).</summary>
    internal static async Task<ImmichSettings> CopiedAsync(AccountsHost host, Guid organization, Guid playlist, DateTimeOffset? after = null)
    {
        for (var tries = 0; ; tries++)
        {
            var item = Assert.Single(await ItemsAsync(host, organization, playlist));
            var settings = Applications.ReadImmich(item.Application, item.Settings)!;
            if ((settings.CopiedAt is { } at && (after is null || at > after) && settings.UpdateId is null) || tries > 100)
            {
                return settings;
            }

            await Task.Delay(100, Ct);
        }
    }

    private static async Task ChangeAsync(AccountsHost host, Guid organization, Guid playlist, Func<ImmichSettings, ImmichSettings> change) =>
        await InPlaylistsAsync(host, organization, async db =>
        {
            var item = await db.Items.SingleAsync(i => i.PlaylistId == playlist, Ct);
            item.Settings = Applications.Write(change(Applications.ReadImmich(item.Application, item.Settings)!));
            return await db.SaveChangesAsync(Ct);
        });

    /// <summary>« Mise à jour automatique » once, every album readable again.</summary>
    private static Task<int> RunAsync(AccountsHost host)
    {
        host.Service<ImmichChecks>().Forget();
        return host.Service<ImmichAutoUpdater>().RunAsync(Ct);
    }

    private static async Task<IReadOnlyList<PublishedContent>> DraftAsync(AccountsHost host, Guid organization, Guid playlist)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await scope.ServiceProvider.GetRequiredService<IPublishedPlaylists>().DraftAsync(playlist, Ct);
    }

    private static async Task<T> InImmichAsync<T>(AccountsHost host, Guid organization, Func<ImmichDbContext, Task<T>> work)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await work(scope.ServiceProvider.GetRequiredService<ImmichDbContext>());
    }
}
