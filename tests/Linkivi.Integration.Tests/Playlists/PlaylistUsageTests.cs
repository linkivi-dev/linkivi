using System.Text.RegularExpressions;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>Where a playlist is shown and where a media is used (spec listes.md, rule 17; medias.md, rule 16).</summary>
public partial class PlaylistUsageTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@horizon-sa.test";
    private const string Other = "lea@atlas.test";

    [Fact]
    public async Task A_playlist_names_its_screens_with_their_state_and_counts_those_outside_the_person_zones()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Paul"), MemberRole.Editor, accueil);
        var owner = await host.SignedInClientAsync(Owner);
        var (noel, _) = await PublishedPlaylistAsync(host, owner, horizon, "Noël", "Sapin");
        await CreateAsync(owner, "Nouvelle liste");
        var (_, onlineToken) = await PairAsync(host, owner, "Accueil 1", accueil, noel);
        var (hall, hallToken) = await PairAsync(host, owner, "Hall", accueil, noel);
        await PairAsync(host, owner, "Salle de réunion", siege, noel);
        await PairAsync(host, owner, "Parvis", accueil);
        foreach (var token in new[] { onlineToken, hallToken })
        {
            await HeartbeatAsync(Device(host, token), (await StateAsync(Device(host, token))).Revision);
        }

        await SaveAsync(owner, hall, await ScreenVersionAsync(host, horizon, hall), "Hall du siège", accueil, noel);

        var ownerPage = await PageAsync(owner, "/playlists");
        var paulPage = await PageAsync(await host.SignedInClientAsync(Paul), "/playlists");
        var filtered = await PageAsync(owner, $"/screens?playlist={noel}");

        Assert.Contains("Sur 3 écrans", ownerPage, StringComparison.Ordinal);
        Assert.Contains("Diffusée sur 3 écrans", ownerPage, StringComparison.Ordinal);
        Assert.Contains("Sur aucun écran", ownerPage, StringComparison.Ordinal);
        Assert.Equal(["ok:Accueil 1", "wait:Hall du siège", "off:Salle de réunion"], Rows(ownerPage));
        Assert.Contains("Sur 3 écrans", paulPage, StringComparison.Ordinal);
        Assert.Equal(["ok:Accueil 1", "wait:Hall du siège"], Rows(paulPage));
        Assert.Contains("1 autre écran hors de vos zones", paulPage, StringComparison.Ordinal);
        Assert.DoesNotContain("Salle de réunion", paulPage, StringComparison.Ordinal);
        Assert.Contains("Accueil 1", filtered, StringComparison.Ordinal);
        Assert.DoesNotContain("Parvis", filtered, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_media_names_its_playlists_with_their_screens_and_another_company_sees_none_of_them()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var owner = await host.SignedInClientAsync(Owner);
        var (noel, images) = await PublishedPlaylistAsync(host, owner, horizon, "Noël", "Sapin");
        await PairAsync(host, owner, "Accueil 1", accueil, noel);
        var promotions = await CreateAsync(owner, "Promotions hiver");
        await AddAsync(owner, promotions, await VersionAsync(host, horizon, promotions), images[0]);
        await ImagesAsync(host, owner, horizon, "Neige");
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Other, "Atlas"));
        var other = await host.SignedInClientAsync(Other);
        await PublishedPlaylistAsync(host, other, atlas, "Atlas", "Façade");

        var page = Flat(await PageAsync(owner, "/media"));
        var otherPage = Flat(await PageAsync(other, "/media"));

        Assert.Contains("Dans 2 listes", page, StringComparison.Ordinal);
        Assert.Contains("Noël sur 1 écran", page, StringComparison.Ordinal);
        Assert.Contains("Promotions hiver sur aucun écran", page, StringComparison.Ordinal);
        Assert.Contains("Dans aucune liste", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Atlas", page, StringComparison.Ordinal);
        Assert.Contains("Dans 1 liste", otherPage, StringComparison.Ordinal);
        Assert.DoesNotContain("Noël", otherPage, StringComparison.Ordinal);
    }

    /// <summary>The state and name of each screen named in the bubbles, in order.</summary>
    private static List<string> Rows(string html) =>
        RowPattern().Matches(html).Select(m => $"{m.Groups[1].Value}:{System.Net.WebUtility.HtmlDecode(m.Groups[2].Value)}").ToList();

    private static string Flat(string html) => System.Net.WebUtility.HtmlDecode(Spaces().Replace(Tags().Replace(html, " "), " "));

    [GeneratedRegex("usage-dot dot-(\\w+)\".*?<span class=\"usage-name\">([^<]*)</span>", RegexOptions.Singleline)]
    private static partial Regex RowPattern();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex("\\s+")]
    private static partial Regex Spaces();
}
