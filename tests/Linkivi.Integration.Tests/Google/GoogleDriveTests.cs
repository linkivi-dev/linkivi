using System.Net;
using Linkivi.Google;
using Linkivi.Google.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Google.GoogleSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Google;

/// <summary>The images, videos and PDFs of Google Drive in a list and on the screens (applications.md, rules 130 to 130 quater), with the fake Google.</summary>
public class GoogleDriveTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Drive = Applications.GoogleDrive;
    internal static readonly string[] Files = ["drive-front", "drive-visit", "drive-plan"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Several_files_make_one_content_that_the_screen_plays_as_images_a_video_and_pages()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, Files);
        var settings = await DriveAsync(host, horizon, list);

        var page = await PageAsync(owner, $"/playlists/{list}");
        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");
        var library = await PageAsync(owner, "/media");
        var player = await PlayerAsync(host, owner, horizon, list);
        var images = (await StateAsync(player)).Images;
        using var film = await player.GetAsync(new Uri(images[1].Url, UriKind.Relative), Ct);

        Assert.Equal([("drive-front", 1, 0), ("drive-visit", 1, 13), ("drive-plan", 2, 0)], settings.Files.Select(f => (f.FileId, f.Pages.Count, f.Seconds)));
        Assert.Equal([false, true, false, false], images.Select(i => i.Video));
        Assert.Equal([10, 13, 10, 10], images.Select(i => i.DurationSeconds));
        Assert.All(images, i => Assert.Equal((0, null), (i.Volume, i.Shuffle)));
        Assert.Equal((HttpStatusCode.OK, "video/mp4"), (film.StatusCode, film.Content.Headers.ContentType?.MediaType));
        Assert.Contains("3 fichiers", page, StringComparison.Ordinal);
        Assert.Contains("10 s chacun", page, StringComparison.Ordinal);
        Assert.Contains("0:43", page, StringComparison.Ordinal);
        Assert.Contains("Repris de Google le ", page, StringComparison.Ordinal);
        Assert.Contains("Vidéo · 0:13", window, StringComparison.Ordinal);
        Assert.Contains("PDF · 2 pages", window, StringComparison.Ordinal);
        Assert.Contains("https://drive.google.com/file/d/drive-plan/view", window, StringComparison.Ordinal);
        Assert.DoesNotContain("Façade", library, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_window_orders_unticks_and_removes_files_and_the_screens_follow_at_the_next_Publier()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, [.. Files, "drive-hall"]);
        var player = await PlayerAsync(host, owner, horizon, list);

        using var saved = await SaveAsync(host, owner, horizon, list, content, ["drive-visit", "drive-plan", "drive-front"], ["drive-visit", "drive-front"],
            ("Order", "random"), ("Seconds", "0:15"), ("Sound", "on"), ("Volume", "60"), ("TransitionSpeed", "slow"), ("Name", "Le Siège en images"));
        using var none = await SaveAsync(host, owner, horizon, list, content, ["drive-visit"], []);
        var before = (await StateAsync(player)).Images;
        using var published = await PublishScreensAsync(owner);
        var after = (await StateAsync(player)).Images;

        Assert.Equal($"/playlists/{list}?done=Saved", Where(saved));
        Assert.Contains("Gardez au moins un fichier coché.", await TextAsync(none), StringComparison.Ordinal);
        Assert.Equal((5, 2), (before.Count, after.Count));
        Assert.Equal([(true, 13, 60), (false, 15, 0)], after.Select(i => (i.Video, i.DurationSeconds, i.Volume)));
        Assert.All(after, i => Assert.Equal(("fade", "slow"), (i.Transition, i.TransitionSpeed)));
        Assert.NotNull(after[0].Shuffle);
        var row = await PageAsync(owner, $"/playlists/{list}");
        Assert.Contains("Le Siège en images", row, StringComparison.Ordinal);
        Assert.Contains("Fondu · lent", row, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Files_added_later_go_after_the_others_and_are_not_offered_twice()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, "drive-front");
        using var picked = await PickForAsync(owner, Drive, list, "drive-front", "drive-hall");
        var before = (await DriveAsync(host, horizon, list)).Files[0];

        var window = await PageAsync(owner, $"/playlists/{list}?add={Drive}&content={content}");
        using var added = await PostAsync(owner, $"/playlists/{list}?add={Drive}&content={content}", "add-google",
            ("Input.Version", await VersionAsync(host, horizon, list)), ("FileId", "drive-front"), ("FileId", "drive-hall"));
        await FinishedAsync(host, horizon);
        var settings = await DriveAsync(host, horizon, list);

        Assert.DoesNotContain("value=\"drive-front\"", window, StringComparison.Ordinal);
        Assert.Contains("value=\"drive-hall\"", window, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{list}?content={content}", Where(added));
        Assert.Equal(["drive-front", "drive-hall"], settings.Files.Select(f => f.FileId));
        Assert.Equal(before, settings.Files[0] with { Pages = before.Pages });
        Assert.All(settings.Files, f => Assert.Single(f.Pages));
    }

    [Fact]
    public async Task A_file_replaced_in_Google_Drive_is_taken_again_alone_and_waits_for_Publier()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, Files);
        var player = await PlayerAsync(host, owner, horizon, list);
        var before = await DriveAsync(host, horizon, list);
        var google = host.Service<FakeGoogleFiles>();

        google.Drive.PlanPages = 3;
        google.Change("drive-plan", FakeGoogleFiles.Changed.AddDays(3));
        await FollowAsync(host, horizon);
        var copies = await FinishedAsync(host, horizon);
        var after = await DriveAsync(host, horizon, list);
        var playing = (await StateAsync(player)).Images.Count;
        var page = await PageAsync(owner, $"/playlists/{list}?content={content}");
        using var published = await PublishScreensAsync(owner);

        Assert.Equal(4, copies.Count);
        Assert.Equal(before.Files[0].Pages, after.Files[0].Pages);
        Assert.Equal((3, null), (after.Files[2].Pages.Count, after.Files[2].UpdateId));
        Assert.Equal((4, 5), (playing, (await StateAsync(player)).Images.Count));
        Assert.Contains("Mis à jour automatiquement le ", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Update_from_Google_asks_at_once_and_says_when_nothing_changed()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, Files);
        var google = host.Service<FakeGoogleFiles>();

        using var current = await SaveAsync(host, owner, horizon, list, content, Files, Files, ("act", "update"));
        var said = await PageAsync(owner, Where(current));
        google.Change("drive-front", FakeGoogleFiles.Changed.AddDays(3));
        using var changed = await SaveAsync(host, owner, horizon, list, content, Files, Files, ("act", "update"));
        var copies = await FinishedAsync(host, horizon);

        Assert.Equal($"/playlists/{list}?content={content}&done=UpToDate", Where(current));
        Assert.Contains("Aucun fichier n’a changé dans Google Drive.", said, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{list}?content={content}", Where(changed));
        Assert.Equal((4, "drive-front"), (copies.Count, copies[^1].FileId));
    }

    [Fact]
    public async Task A_file_deleted_from_Google_Drive_is_told_and_keeps_playing()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, Files);
        host.Service<FakeGoogleFiles>().Delete("drive-front");
        await FollowAsync(host, horizon);

        var page = await PageAsync(owner, $"/playlists/{list}");
        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");
        var player = await PlayerAsync(host, owner, horizon, list);

        Assert.Contains("1 fichier supprimé de Google Drive", page, StringComparison.Ordinal);
        Assert.Contains("La dernière version reprise continue de passer.", window, StringComparison.Ordinal);
        Assert.Equal(4, (await StateAsync(player)).Images.Count);
    }

    [Fact]
    public async Task A_file_refused_or_too_heavy_says_why_and_the_others_play()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        host.Service<FakeGoogleFiles>().Drive.Refused["drive-hall"] = true;
        var (owner, horizon, list, content) = await PlacedAsync(host, "drive-front", "drive-hall", "drive-heavy");

        var copies = await FinishedAsync(host, horizon);
        var page = await PageAsync(owner, $"/playlists/{list}");
        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");
        var player = await PlayerAsync(host, owner, horizon, list);

        Assert.Equal([GoogleCopyProblem.None, GoogleCopyProblem.Refused, GoogleCopyProblem.TooHeavy], copies.Select(c => c.Problem));
        Assert.Contains("2 fichiers n’ont pas pu être repris", page, StringComparison.Ordinal);
        Assert.Contains("« Hall.png » : Google ne donne pas ce fichier", window, StringComparison.Ordinal);
        Assert.Contains("« Film complet.mp4 » : trop lourd pour votre offre", window, StringComparison.Ordinal);
        Assert.Single((await StateAsync(player)).Images);
    }

    [Fact]
    public async Task A_content_that_turns_out_to_last_more_than_an_hour_stays_out_of_the_screens_until_files_are_unticked()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, Files);
        var tooLong = Applications.Write(await DriveAsync(host, horizon, list) with { SecondsPerImage = 1800 });
        await InPlaylistsAsync(host, horizon, db => db.Items.ExecuteUpdateAsync(s => s.SetProperty(i => i.Settings, tooLong), Ct));
        var page = await PageAsync(owner, $"/playlists/{list}");
        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");
        var player = await PlayerAsync(host, owner, horizon, list);
        var before = (await StateAsync(player)).Images;

        using var refused = await SaveAsync(host, owner, horizon, list, content, Files, Files, ("Seconds", "30:00"));
        using var saved = await SaveAsync(host, owner, horizon, list, content, Files, ["drive-front"], ("Seconds", "30:00"));
        using var published = await PublishScreensAsync(owner);

        Assert.Contains("Plus de 100 images ou de 60 minutes", page, StringComparison.Ordinal);
        Assert.Contains("il ne passe pas sur les écrans", window, StringComparison.Ordinal);
        Assert.Empty(before);
        Assert.Contains("ou durerait plus de 60 minutes.", await TextAsync(refused), StringComparison.Ordinal);
        Assert.Single((await StateAsync(player)).Images);
    }

    [Fact]
    public async Task Preparing_is_told_before_Publier_until_the_first_files_are_there()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, _) = await PlacedAsync(host, Files);
        await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0], list);
        await InGoogleAsync(host, horizon, async db =>
        {
            foreach (var copy in db.Copies)
            {
                copy.State = GoogleCopyState.Running;
            }

            return await db.SaveChangesAsync(Ct);
        });
        var fresh = await DriveAsync(host, horizon, list);
        await InPlaylistsAsync(host, horizon, async db =>
        {
            foreach (var item in db.Items)
            {
                item.Settings = Applications.Write(fresh with { Files = [.. fresh.Files.Select(f => f with { CopiedAt = null, Pages = [] })] });
            }

            (await db.Playlists.SingleAsync(Ct)).DraftRevision++;

            return await db.SaveChangesAsync(Ct);
        });

        var page = await PageAsync(owner, $"/playlists/{list}");
        var warned = await TextAsync(await PublishScreensAsync(owner));

        Assert.Contains("Préparation · fichier 1 sur 3", page, StringComparison.Ordinal);
        Assert.Contains("1 contenu en préparation.", page, StringComparison.Ordinal);
        Assert.Contains("« Façade.jpg +2 » (liste « Accueil ») est encore en préparation.", warned, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Another_company_neither_sees_the_files_nor_adds_them()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, _) = await PlacedAsync(host, Files);
        var media = (await DriveAsync(host, horizon, list)).Files[0].Pages[0];
        var copy = (await FinishedAsync(host, horizon))[0].Id;
        var workshop = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("bruno@atelier.test", "Atelier Nord"));
        var other = await host.SignedInClientAsync("bruno@atelier.test");
        var hers = await CreateAsync(other, "Accueil");
        using var installed = await InstallAsync(other, Drive);
        using var connected = await ConnectAsync(other);

        var window = await PageAsync(other, $"/playlists/{hers}?add={Drive}");
        using var added = await AddAsync(other, hers, await VersionAsync(host, workshop, hers), "drive-front", app: Drive);
        using var mine = await owner.GetAsync(new Uri($"/media/{media}", UriKind.Relative), Ct);
        using var theirs = await other.GetAsync(new Uri($"/media/{media}", UriKind.Relative), Ct);
        using var progress = await other.GetAsync(new Uri($"{IGoogleFiles.CopiesPath}/{copy}", UriKind.Relative), Ct);

        Assert.DoesNotContain("Façade", window, StringComparison.Ordinal);
        Assert.Contains("Ces fichiers ont été supprimés de Google Drive", await TextAsync(added), StringComparison.Ordinal);
        Assert.Empty(await ItemsAsync(host, workshop, hers));
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.NotFound, HttpStatusCode.NotFound), (mine.StatusCode, theirs.StatusCode, progress.StatusCode));
    }

    /// <summary>These files in one content of the list « Accueil » of Horizon SA, their copies finished.</summary>
    internal static async Task<(HttpClient Owner, Guid Horizon, Guid List, Guid Content)> PlacedAsync(AccountsHost host, params string[] files)
    {
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var list = await CreateAsync(owner, "Accueil");
        using var installed = await InstallAsync(owner, Drive);
        using var connected = await ConnectAsync(owner);
        using var picked = await PickForAsync(owner, Drive, list, files);
        using var added = await PostAsync(owner, $"/playlists/{list}?add={Drive}", "add-google",
            [("Input.Version", await VersionAsync(host, horizon, list)), .. files.Select(f => ("FileId", f))]);
        Assert.Equal($"/playlists/{list}?done=Added", Where(added));
        await FinishedAsync(host, horizon);
        return (owner, horizon, list, Assert.Single(await ItemsAsync(host, horizon, list)).Id);
    }

    internal static async Task<GoogleDriveSettings> DriveAsync(AccountsHost host, Guid organization, Guid list)
    {
        var item = Assert.Single(await ItemsAsync(host, organization, list));
        return Applications.ReadGoogleDrive(item.Application, item.Settings)!;
    }

    /// <summary>The window of the content posted with these files, in order, and those ticked.</summary>
    internal static async Task<HttpResponseMessage> SaveAsync(
        AccountsHost host, HttpClient client, Guid organization, Guid list, Guid content, string[] files, string[] ticked, params (string Key, string Value)[] changed)
    {
        (string Key, string Value)[] all = [("Order", "sequence"), ("Seconds", "0:10"), ("Transition", "fade"), ("Fit", "whole"), ("Background", "blur")];
        return await WindowAsync(client, list, content, await VersionAsync(host, organization, list),
            [.. files.Select(f => ("File", f)), .. ticked.Select(f => ("Passes", f)), .. all.Where(f => changed.All(c => c.Key != f.Key)), .. changed]);
    }

    private static async Task<string> TextAsync(HttpResponseMessage response) => WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(Ct));

    /// <summary>A screen that shows the list, as published now.</summary>
    private static async Task<HttpClient> PlayerAsync(AccountsHost host, HttpClient client, Guid organization, Guid list)
    {
        var (_, token) = await PairAsync(host, client, "Accueil 1", (await ZonesAsync(host, organization))[0], list);
        using var published = await PublishScreensAsync(client);
        return Device(host, token);
    }
}
