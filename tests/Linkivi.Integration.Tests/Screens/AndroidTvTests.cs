using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Player;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>
/// What the server gives the Android TV shell (players.md, rules 20, 25 and 27; organisations.md, rule 4 bis; ADR 0023): the code of
/// the hidden settings, the device type, the APK.
/// </summary>
public class AndroidTvTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Editor = "paul@atlas.test";

    [Fact]
    public async Task The_settings_code_is_drawn_at_creation_shown_to_managers_and_sent_to_the_screens_without_publishing()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (_, token) = await PairAsync(host, owner, "Hall 2", zone);
        var device = Device(host, token);
        var first = await CodeAsync(host, horizon);
        var before = await StateAsync(device);
        var page = await PageAsync(owner, "/organization/settings");

        var changed = await PostAsync(owner, "/organization/settings", "screen-code", ("change", "code"));
        var second = await CodeAsync(host, horizon);
        var after = await StateAsync(device);
        var done = await PageAsync(owner, changed.Headers.Location!.PathAndQuery);

        Assert.Matches("^[0-9]{4}$", first);
        Assert.Equal(first, before.SettingsCode);
        Assert.Contains("Code des réglages des écrans", page, StringComparison.Ordinal);
        Assert.Contains($">{first}<", page, StringComparison.Ordinal);
        Assert.Equal("/organization/settings?code=true", changed.Headers.Location?.PathAndQuery);
        Assert.Matches("^[0-9]{4}$", second);
        Assert.NotEqual(first, second);
        Assert.Equal(second, after.SettingsCode);
        Assert.Equal(before.Revision, after.Revision);
        Assert.Contains("Nouveau code enregistré.", done, StringComparison.Ordinal);
        Assert.Contains($">{second}<", done, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_editor_neither_sees_nor_changes_the_settings_code()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Editor, "Paul"), MemberRole.Editor);
        var editor = await host.SignedInClientAsync(Editor);
        var code = await CodeAsync(host, horizon);

        var page = await PageAsync(editor, "/organization/settings");
        await PostAsync(editor, "/organization/settings", "screen-code", ("change", "code"));

        Assert.DoesNotContain(code, page, StringComparison.Ordinal);
        Assert.Equal(code, await CodeAsync(host, horizon));
    }

    [Fact]
    public async Task An_android_tv_says_what_it_is_when_asking_for_a_code_and_in_its_signs_of_life()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var response = await host.CreateClient().PostAsJsonAsync(
            new Uri("/api/player/v1/pairing", UriKind.Relative), new PairingDevice("androidtv", 1920, 1080), TestContext.Current.CancellationToken);
        var code = (await response.Content.ReadFromJsonAsync<PairingCode>(TestContext.Current.CancellationToken))!;

        var check = await owner.GetFromJsonAsync<JsonElement>(new Uri($"/screens/code?value={code.Code}", UriKind.Relative), TestContext.Current.CancellationToken);
        await ConnectAsync(owner, code.Code, "Hall 2", zone);
        var device = Device(host, code.Secret);
        await device.PostAsJsonAsync(
            new Uri("/api/player/v1/heartbeat", UriKind.Relative), new PlayerHeartbeat("androidtv", "1.0", (await StateAsync(device)).Revision), TestContext.Current.CancellationToken);
        var screens = await PageAsync(owner, "/screens");

        Assert.Equal("Android TV · 1920 × 1080", check.GetProperty("detail").GetString());
        Assert.Contains("Android TV · player 1.0", screens, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_apk_is_downloaded_at_android_once_it_is_put_on_the_server()
    {
        var apk = Path.Combine(Path.GetTempPath(), $"linkivi-{Guid.NewGuid():N}.apk");
        await File.WriteAllBytesAsync(apk, [0x50, 0x4B, 0x03, 0x04], TestContext.Current.CancellationToken);
        var database = await postgres.CreateDatabaseAsync();
        await using var without = new AccountsHost(database);
        await using var with = new AccountsHost(database, ("Android:Apk", apk));

        var missing = await without.CreateClient().GetAsync(new Uri("/android", UriKind.Relative), TestContext.Current.CancellationToken);
        var found = await with.CreateClient().GetAsync(new Uri("/android", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        Assert.Equal("application/vnd.android.package-archive", found.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Linkivi.apk", found.Content.Headers.ContentDisposition?.FileNameStar ?? found.Content.Headers.ContentDisposition?.FileName);
        Assert.Equal(4, (await found.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).Length);
        File.Delete(apk);
    }

    [Fact]
    public async Task The_apk_built_by_the_ci_is_downloaded_with_its_version_in_its_name()
    {
        var apk = Path.Combine(Path.GetTempPath(), $"linkivi-{Guid.NewGuid():N}.apk");
        await using (var zip = new ZipArchive(File.Create(apk), ZipArchiveMode.Create))
        {
            await using var version = new StreamWriter(zip.CreateEntry("assets/version.txt").Open());
            await version.WriteAsync("1.0.181\n");
        }

        var database = await postgres.CreateDatabaseAsync();
        await using var with = new AccountsHost(database, ("Android:Apk", apk));

        var found = await with.CreateClient().GetAsync(new Uri("/android", UriKind.Relative), TestContext.Current.CancellationToken);
        var offered = await with.CreateClient().GetFromJsonAsync<JsonElement>(new Uri("/android/version", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal("Linkivi-1.0.181.apk", found.Content.Headers.ContentDisposition?.FileNameStar ?? found.Content.Headers.ContentDisposition?.FileName);
        Assert.Equal("1.0.181", offered.GetProperty("version").GetString());
        Assert.Equal(new FileInfo(apk).Length, offered.GetProperty("size").GetInt64());
        File.Delete(apk);
    }

    [Fact]
    public async Task No_update_is_offered_without_an_apk_or_without_its_version()
    {
        var apk = Path.Combine(Path.GetTempPath(), $"linkivi-{Guid.NewGuid():N}.apk");
        await File.WriteAllBytesAsync(apk, [0x50, 0x4B, 0x03, 0x04], TestContext.Current.CancellationToken);
        var database = await postgres.CreateDatabaseAsync();
        await using var without = new AccountsHost(database);
        await using var unnumbered = new AccountsHost(database, ("Android:Apk", apk));

        var none = await without.CreateClient().GetAsync(new Uri("/android/version", UriKind.Relative), TestContext.Current.CancellationToken);
        var unknown = await unnumbered.CreateClient().GetAsync(new Uri("/android/version", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        File.Delete(apk);
    }

    private static Task<string> CodeAsync(AccountsHost host, Guid organization) =>
        InAsync(host, organization, db => Task.FromResult(db.Organizations.Single().ScreenSettingsCode));
}
