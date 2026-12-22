using System.Net.Http.Headers;
using System.Text.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OfferLimitSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Media;

/// <summary>Spec medias.md, rules 10 to 10 quater: what the offer refuses at the import, what is proposed instead, and the storage gauge.</summary>
public class MediaLimitTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task During_the_trial_a_video_too_long_is_refused_with_the_offers_that_take_it_and_the_other_files_join_the_library()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await OnPlanAsync(host, horizon, Plan.Free);
        var owner = await host.SignedInClientAsync(Owner);

        var alone = await TextAsync(await ImportAsync(owner, ("Visite.mp4", FakeVideo("duration=600"))));
        var both = await TextAsync(await ImportAsync(owner, ("Visite.mp4", FakeVideo("duration=600")), ("Façade.png", Png(64, 40))));
        var limit = await TextAsync(await ImportAsync(owner, ("Accueil.mp4", FakeVideo("duration=300.8"))));
        var names = await InMediaAsync(host, horizon, db => db.Items.Select(i => i.Name).Order().ToListAsync(Ct));
        // The accepted video uses the work folder until it is converted; only the refused ones must leave nothing there.
        var accepted = await InMediaAsync(host, horizon, db => db.Items.Where(i => i.Name == "Accueil").Select(i => i.Id).SingleAsync(Ct));
        await ConvertedAsync(host, horizon, accepted);

        Assert.Contains("Trop longue : 5 minutes au plus par vidéo pendant l'essai.", alone, StringComparison.Ordinal);
        Assert.Contains("« Visite » passe avec Essentiel ou Pro", alone, StringComparison.Ordinal);
        Assert.Contains("Votre essai continue", alone, StringComparison.Ordinal);
        Assert.Contains("href=\"/organization/offer?choose=1\"", alone, StringComparison.Ordinal);
        Assert.Contains("« Visite » dure 10:00 : 5 minutes au plus par vidéo pendant l'essai.", both, StringComparison.Ordinal);
        Assert.Contains("1 fichier importé", limit, StringComparison.Ordinal);
        Assert.Equal(["Accueil", "Façade"], names);
        Assert.Empty(Directory.GetFiles(Path.Combine(host.MediaRoot, ".work")));
    }

    [Fact]
    public async Task A_video_too_heavy_sends_the_owner_to_Pro_the_others_to_the_owner_and_nobody_when_no_offer_takes_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Paul"), MemberRole.Admin);
        await OnPlanAsync(host, horizon, Plan.Essential);
        await LimitsAsync(host, horizon, essential: new PlanLimits(1, 15, 20), pro: new PlanLimits(3, 60, 100));
        var owner = await host.SignedInClientAsync(Owner);
        var admin = await host.SignedInClientAsync(Paul);
        var (heavy, heavier) = (Heavy(2), Heavy(4));

        var owned = await TextAsync(await ImportAsync(owner, ("Visite.mp4", heavy)));
        var asked = await TextAsync(await ImportAsync(admin, ("Visite.mp4", heavy)));
        var beyond = await TextAsync(await ImportAsync(owner, ("Visite.mp4", heavier)));

        Assert.Contains("Trop lourde : 1 Mo au plus par vidéo avec Essentiel.", owned, StringComparison.Ordinal);
        Assert.Contains("« Visite » passe avec Pro", owned, StringComparison.Ordinal);
        Assert.Contains("Passer à Pro", owned, StringComparison.Ordinal);
        Assert.Contains("Avec Pro, une vidéo peut peser jusqu'à 3 Mo.", asked, StringComparison.Ordinal);
        Assert.Matches("Demandez à [^,]+, propriétaire du compte\\.", asked);
        Assert.DoesNotContain("/organization/offer?", asked, StringComparison.Ordinal);
        Assert.Matches("data-advice-offers hidden[^>]*>[\\s\\S]*data-advice-help(?! hidden)", beyond);
        Assert.Equal(0, await InMediaAsync(host, horizon, db => db.Items.CountAsync(Ct)));
    }

    [Fact]
    public async Task The_gauge_shows_from_80_percent_and_a_full_library_refuses_new_files_only()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Paul, "Atlas"));
        await OnPlanAsync(host, horizon, Plan.Essential);
        await OnPlanAsync(host, atlas, Plan.Essential);
        var owner = await host.SignedInClientAsync(Owner);
        var other = await host.SignedInClientAsync(Paul);
        await ImportAsync(owner, ("Façade.png", Png(64, 40)));

        await UsedAsync(host, horizon, 15 * Gigabyte);
        var quiet = await PageAsync(owner, "/media");
        await UsedAsync(host, horizon, 17 * Gigabyte);
        var warned = await PageAsync(owner, "/media");
        var elsewhere = await PageAsync(other, "/media");
        await UsedAsync(host, horizon, 20 * Gigabyte);
        var full = await PageAsync(owner, "/media");
        var window = await PageAsync(owner, "/media?import=true");
        var refused = await TextAsync(await ImportAsync(owner, ("Hall.png", Png(64, 40))));
        await ImportAsync(other, ("Hall.png", Png(64, 40)));

        Assert.DoesNotContain("data-storage-gauge", quiet, StringComparison.Ordinal);
        Assert.Contains("data-storage-gauge=\"85\"", warned, StringComparison.Ordinal);
        Assert.Contains("Il reste 3 Go sur 20 Go", warned, StringComparison.Ordinal);
        Assert.Contains("Ajouter du stockage", warned, StringComparison.Ordinal);
        Assert.DoesNotContain("data-storage-gauge", elsewhere, StringComparison.Ordinal);
        Assert.Contains("Votre bibliothèque est pleine", full, StringComparison.Ordinal);
        Assert.Contains("href=\"/media?use=no", window, StringComparison.Ordinal);
        Assert.DoesNotContain("type=\"file\"", window, StringComparison.Ordinal);
        Assert.Contains("Plus assez de place", refused, StringComparison.Ordinal);
        Assert.Equal(1, await InMediaAsync(host, horizon, db => db.Items.CountAsync(Ct)));
        Assert.Equal(1, await InMediaAsync(host, atlas, db => db.Items.CountAsync(Ct)));
    }

    [Fact]
    public async Task The_browser_reads_the_limits_and_the_media_window_of_a_list_and_the_composition_tool_give_the_reason()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Paul"), MemberRole.Viewer);
        await OnPlanAsync(host, horizon, Plan.Essential);
        var owner = await host.SignedInClientAsync(Owner);
        var viewer = await host.SignedInClientAsync(Paul);
        var list = await CreateAsync(owner, "Accueil");

        var rules = JsonDocument.Parse(await owner.GetStringAsync(new Uri("/media/import-rules", UriKind.Relative), Ct)).RootElement;
        var note = await owner.GetStringAsync(new Uri("/media/import-note?name=Visite.mp4&size=817889280&seconds=60", UriKind.Relative), Ct);
        using var fits = await owner.GetAsync(new Uri("/media/import-note?name=Visite.mp4&size=1000&seconds=60", UriKind.Relative), Ct);
        using var viewed = await viewer.GetAsync(new Uri("/media/import-rules", UriKind.Relative), Ct);
        using var picker = await SendAsync(owner, $"/playlists/{list}?add=video", $"/playlists/{list}?add=video", "picker-import");
        var picked = await TextAsync(picker);
        using var composer = await SendAsync(owner, $"/playlists/{list}?add=video", "/compositions/media", null);
        var composed = JsonDocument.Parse(await composer.Content.ReadAsStringAsync(Ct)).RootElement;

        Assert.Equal((500L * 1024 * 1024, 900, 20 * Gigabyte),
            (rules.GetProperty("videoBytes").GetInt64(), rules.GetProperty("videoSeconds").GetInt32(), rules.GetProperty("room").GetInt64()));
        Assert.Equal("Trop lourde : 500 Mo au plus par vidéo avec Essentiel.", rules.GetProperty("heavy").GetString());
        Assert.Equal("« Visite » pèse 780 Mo : 500 Mo au plus par vidéo avec Essentiel.", JsonDocument.Parse(note).RootElement.GetProperty("text").GetString());
        Assert.Equal(System.Net.HttpStatusCode.NotFound, fits.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, viewed.StatusCode);
        Assert.Contains("« Visite » dure 20:00 : 15 minutes au plus par vidéo avec Essentiel.", picked, StringComparison.Ordinal);
        Assert.Contains("Passer à Pro", picked, StringComparison.Ordinal);
        Assert.Equal("Passer à Pro", composed.GetProperty("note").GetProperty("linkText").GetString());
        Assert.Equal(0, composed.GetProperty("media").GetArrayLength());
    }

    /// <summary>A video of 20 minutes sent as the media window of a list or the composition tool do.</summary>
    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string page, string address, string? handler)
    {
        var token = await AccountsHost.FormTokenAsync(client, page);
        using var form = new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" } };
        if (handler is not null)
        {
            form.Add(new StringContent(handler), "_handler");
        }

        var file = new ByteArrayContent(FakeVideo("duration=1200"));
        file.Headers.ContentType = new MediaTypeHeaderValue("video/mp4");
        form.Add(file, "files", "Visite.mp4");
        return await client.PostAsync(new Uri(address, UriKind.Relative), form, Ct);
    }

    private static byte[] Heavy(int megabytes) => [.. FakeVideo("duration=60"), .. new byte[megabytes * 1024 * 1024]];

    /// <summary>The library as if its only media had this weight.</summary>
    private static Task<int> UsedAsync(AccountsHost host, Guid organization, long bytes) =>
        InMediaAsync(host, organization, db => db.Items.ExecuteUpdateAsync(i => i.SetProperty(x => x.Size, bytes), Ct));
}
