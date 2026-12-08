using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Programming a list on screens (ecrans.md, rules 31 to 40; ADR 0020).</summary>
public class ListScheduleTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task A_programmed_list_waits_for_Publier_then_reaches_the_device_with_its_images()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (own, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var (promo, images) = await PublishedPlaylistAsync(host, owner, horizon, "Promo", "Offre");
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", zone, own);
        var device = Device(host, token);
        var before = await StateAsync(device);
        var hidden = await device.GetAsync(new Uri($"/api/player/v1/media/{images[0]}", UriKind.Relative), TestContext.Current.CancellationToken);

        var saved = await ProgramAsync(owner, promo, "screens", [screen], ("hours-mode", "some"), ("start", "12:00"), ("end", "14:00"));
        var page = await PageAsync(owner, saved.Headers.Location!.PathAndQuery);
        var pending = await PageAsync(owner, "/screens");
        var waiting = await StateAsync(device);
        await PublishScreensAsync(owner);
        var state = await StateAsync(device);
        var shown = await device.GetAsync(new Uri($"/api/player/v1/media/{images[0]}", UriKind.Relative), TestContext.Current.CancellationToken);
        var published = await PageAsync(owner, "/screens");
        var refused = await PostAsync(owner, $"/playlists/{promo}?delete=true", "delete-playlist");

        Assert.Null(before.Slots);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.EndsWith("&done=saved", saved.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains("Programmation enregistrée. Publiez pour l’envoyer aux écrans.", page, StringComparison.Ordinal);
        Assert.Contains("Tous les jours, de 12:00 à 14:00 · Sans fin", page, StringComparison.Ordinal);
        Assert.Contains("class=\"screen-pending\"", pending, StringComparison.Ordinal);
        Assert.Equal(before.Revision, waiting.Revision);
        Assert.NotEqual(before.Revision, state.Revision);
        Assert.Equal("Europe/Zurich", state.TimeZone);
        var slot = Assert.Single(state.Slots!);
        Assert.Equal((0b111_1111, 720, 840), (slot.Days, slot.Start, slot.End));
        Assert.Equal([$"/api/player/v1/media/{images[0]}"], slot.Images.Select(i => i.Url));
        Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        Assert.DoesNotContain("class=\"screen-pending\"", published, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    [Fact]
    public async Task The_newest_schedule_comes_first_warns_of_the_overlap_and_can_be_moved_paused_and_deleted()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (promo, _) = await PublishedPlaylistAsync(host, owner, horizon, "Promo", "Offre");
        var (night, _) = await PublishedPlaylistAsync(host, owner, horizon, "Nuit", "Lune");
        await PairAsync(host, owner, "Accueil 1", zone);
        await ProgramAsync(owner, promo, "zones", [zone]);
        var second = await ProgramAsync(owner, night, "all", [], ("hours-mode", "some"), ("start", "22:00"), ("end", "06:00"));
        var ids = await IdsAsync(host, horizon);

        var warned = await PageAsync(owner, second.Headers.Location!.PathAndQuery);
        var moved = await PostAsync(owner, "/schedules", "schedule-act", ("act", $"down:{ids[0]}"));
        var order = await IdsAsync(host, horizon);
        var paused = await PostAsync(owner, "/schedules", "schedule-act", ("act", $"pause:{ids[0]}"));
        var deleted = await PostAsync(owner, $"/schedules?delete={ids[1]}", "schedule-delete");

        Assert.Contains("&with=Promo", second.Headers.Location!.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains("Elle chevauche « Promo » : la plus haute dans la liste passe en premier.", warned, StringComparison.Ordinal);
        Assert.Contains("Chevauche « Nuit », qui passe avant.", warned, StringComparison.Ordinal);
        Assert.Equal(night, (await ScheduleAsync(host, horizon, ids[0])).PlaylistId);
        Assert.EndsWith("&done=down", moved.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Equal([ids[1], ids[0]], order);
        Assert.EndsWith("&done=pause", paused.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.True((await ScheduleAsync(host, horizon, ids[0])).Paused);
        Assert.EndsWith("&done=deleted", deleted.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Equal([ids[0]], await IdsAsync(host, horizon));
    }

    [Fact]
    public async Task An_editor_programs_only_on_their_zones_and_never_on_all_screens()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Editor, accueil);
        var owner = await host.SignedInClientAsync(Owner);
        var (promo, _) = await PublishedPlaylistAsync(host, owner, horizon, "Promo", "Offre");
        var (night, _) = await PublishedPlaylistAsync(host, owner, horizon, "Nuit", "Lune");
        var (hall, _) = await PairAsync(host, owner, "Hall", accueil);
        var (meeting, _) = await PairAsync(host, owner, "Salle de réunion", siege);
        await ProgramAsync(owner, night, "screens", [meeting]);
        await ProgramAsync(owner, night, "all", []);
        var editor = await host.SignedInClientAsync(Paul);

        var all = await TextAsync(await ProgramAsync(editor, promo, "all", []));
        var outside = await TextAsync(await ProgramAsync(editor, promo, "zones", [siege]));
        var mine = await ProgramAsync(editor, promo, "screens", [hall]);
        var page = await PageAsync(editor, "/schedules");
        var theirs = await IdsAsync(host, horizon);
        var paused = await TextAsync(await PostAsync(editor, "/schedules", "schedule-act", ("act", $"pause:{theirs[^1]}")));

        Assert.Contains("Vous ne pouvez programmer que sur les écrans de vos zones.", all, StringComparison.Ordinal);
        Assert.Contains("Vous ne pouvez programmer que sur les écrans de vos zones.", outside, StringComparison.Ordinal);
        Assert.Contains("&done=saved&with=Nuit", mine.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.DoesNotContain("Salle de réunion", page, StringComparison.Ordinal);
        Assert.Contains("Tous les écrans", page, StringComparison.Ordinal);
        Assert.Equal(2, CountOf(page, "data-schedule="));
        Assert.Equal(1, CountOf(page, "aria-label=\"Supprimer la programmation"));
        Assert.Contains("Vous ne pouvez programmer que sur les écrans de vos zones.", paused, StringComparison.Ordinal);
        Assert.False((await ScheduleAsync(host, horizon, theirs[^1])).Paused);
    }

    [Fact]
    public async Task Another_organization_neither_sees_the_schedules_nor_programs_with_them()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Paul, "Atlas"));
        var claire = await host.SignedInClientAsync(Owner);
        var paul = await host.SignedInClientAsync(Paul);
        var (promo, _) = await PublishedPlaylistAsync(host, claire, horizon, "Promo", "Offre");
        var (logo, _) = await PublishedPlaylistAsync(host, paul, atlas, "Logo Atlas", "Logo");
        var (screen, _) = await PairAsync(host, claire, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        await PairAsync(host, paul, "Atlas 1", (await ZonesAsync(host, atlas))[0]);
        await ProgramAsync(claire, promo, "screens", [screen]);
        var id = (await IdsAsync(host, horizon))[0];

        var page = await PageAsync(paul, "/schedules");
        var borrowed = await TextAsync(await ProgramAsync(claire, logo, "all", []));
        var foreign = await TextAsync(await ProgramAsync(paul, logo, "screens", [screen]));
        var deleted = await PostAsync(paul, $"/schedules?delete={id}", "schedule-delete");

        Assert.Contains("Aucune programmation", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Promo", page, StringComparison.Ordinal);
        Assert.Contains("Choisissez une liste.", borrowed, StringComparison.Ordinal);
        Assert.Contains("Choisissez au moins une zone ou un écran.", foreign, StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.Redirect, deleted.StatusCode);
        Assert.Equal([id], await IdsAsync(host, horizon));
        Assert.Empty(await IdsAsync(host, atlas));
    }

    /// <summary>« Programmer une liste », every day all day unless the fields say otherwise.</summary>
    private static Task<HttpResponseMessage> ProgramAsync(HttpClient client, Guid playlist, string target, Guid[] targets, params (string Key, string Value)[] fields) =>
        PostAsync(client, "/schedules?new=true", "schedule",
            [("playlist", playlist.ToString()), ("target", target), .. targets.Select(t => (target == "zones" ? "zone" : "screen", t.ToString())),
             ("period-mode", "none"), .. fields.Any(f => f.Key == "hours-mode") ? fields : [("hours-mode", "all"), .. fields]]);

    /// <summary>The schedules of the organization, by priority.</summary>
    private static Task<List<Guid>> IdsAsync(AccountsHost host, Guid organization) =>
        InScreensAsync(host, organization, db => db.Schedules.OrderBy(s => s.Rank).ThenByDescending(s => s.CreatedAt).Select(s => s.Id).ToListAsync(TestContext.Current.CancellationToken));

    private static Task<Linkivi.Screens.Schedules.PlaylistSchedule> ScheduleAsync(AccountsHost host, Guid organization, Guid id) =>
        InScreensAsync(host, organization, db => db.Schedules.AsNoTracking().SingleAsync(s => s.Id == id, TestContext.Current.CancellationToken));

    private static int CountOf(string page, string text) => page.Split(text).Length - 1;
}
