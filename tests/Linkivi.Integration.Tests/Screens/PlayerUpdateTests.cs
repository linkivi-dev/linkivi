using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Screens.Remote;
using Linkivi.Screens.Updates;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.RemoteSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;
using static Linkivi.Integration.Tests.Screens.UpdateSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>The updates of the players, one screen after the other (ecrans.md, rules 66 and 67). The accounts are in Essential: every offer has it.</summary>
public class PlayerUpdateTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private static async Task<(Guid Organization, HttpClient Owner, Guid Zone)> ClaireAsync(AccountsHost host)
    {
        var organization = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        return (organization, await host.SignedInClientAsync(Owner), (await ZonesAsync(host, organization))[0]);
    }

    [Fact]
    public async Task Each_screen_waits_for_the_one_before_to_come_back_in_the_new_version()
    {
        await using var host = await HostAsync(postgres);
        var (horizon, owner, zone) = await ClaireAsync(host);
        var (first, one) = await LatePiAsync(host, owner, "Accueil 1", zone);
        var (second, two) = await LatePiAsync(host, owner, "Accueil 2", zone);

        var asked = await UpdateAllAsync(owner);
        var order = await TakeAsync(host, horizon, first, one);
        await TellAsync(one, order, "downloading", 42);
        await TurnAsync(host);
        var during = await PageAsync(owner, "/settings/updates");
        var orders = await CommandsAsync(host, horizon);
        await TellAsync(one, order, "installing");
        await BeatAsync(one, "raspberry", New);
        await BeatAsync(two, "raspberry", Old);
        var back = await PageAsync(owner, "/settings/updates");
        await TurnAsync(host);
        var after = await PageAsync(owner, "/settings/updates");
        await TakeAsync(host, horizon, second, two);
        await BeatAsync(two, "raspberry", New);
        await TurnAsync(host);
        var end = await PageAsync(owner, "/settings/updates?show=all");
        var history = await PageAsync(owner, $"/screens?open={first}&tab=remote");

        Assert.Equal("/settings/updates?started=2", asked.Headers.Location?.PathAndQuery);
        Assert.Equal(("Downloading", "Waiting"), (LineOf(during, first), LineOf(during, second)));
        Assert.Contains("Téléchargement 42 %", during, StringComparison.Ordinal);
        Assert.Contains("Mise à jour de 2 players", during, StringComparison.Ordinal);
        Assert.Equal([(first, RemoteAction.Update, New)], orders.Select(o => (o.ScreenId, o.Action, o.Version)));
        Assert.Equal("Current", LineOf(back, first));
        Assert.Equal(("Current", "Downloading"), (LineOf(after, first), LineOf(after, second)));
        Assert.Equal(("Current", "Current"), (LineOf(end, first), LineOf(end, second)));
        Assert.Contains("Tous vos players sont à jour", end, StringComparison.Ordinal);
        Assert.Contains("2 players à jour", end, StringComparison.Ordinal);
        Assert.Contains($"Mise à jour en {New}", history, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_failure_stops_the_others_and_says_which_screen_then_all_can_be_asked_again()
    {
        await using var host = await HostAsync(postgres);
        var (horizon, owner, zone) = await ClaireAsync(host);
        var (first, one) = await LatePiAsync(host, owner, "Accueil 1", zone);
        var (second, _) = await LatePiAsync(host, owner, "Accueil 2", zone);
        await UpdateAllAsync(owner);

        await TellAsync(one, await TakeAsync(host, horizon, first, one), "failed", reason: "download");
        var page = await PageAsync(owner, "/settings/updates");
        var again = await UpdateAllAsync(owner);

        Assert.Equal(("Failed", "Available"), (LineOf(page, first), LineOf(page, second)));
        Assert.Contains("Téléchargement interrompu. L’écran garde sa version.", page, StringComparison.Ordinal);
        Assert.Contains("Pas mis à jour : arrêt après l’échec", page, StringComparison.Ordinal);
        Assert.Equal("/settings/updates?started=2", again.Headers.Location?.PathAndQuery);
        Assert.Equal(UpdateState.Sent, (await UpdateOfAsync(host, horizon, first)).State);
        Assert.Equal(UpdateState.Waiting, (await UpdateOfAsync(host, horizon, second)).State);
    }

    [Fact]
    public async Task What_is_asked_after_a_failure_goes_and_a_download_that_no_longer_moves_is_one()
    {
        await using var host = await HostAsync(postgres);
        var (horizon, owner, zone) = await ClaireAsync(host);
        var (old, device) = await LateAndroidAsync(host, owner, "Accueil 1", zone, "confirm", "Android 9");
        var (second, two) = await LatePiAsync(host, owner, "Accueil 2", zone);
        var (third, _) = await LatePiAsync(host, owner, "Accueil 3", zone);
        await UpdateAsync(owner, old, confirmed: true);
        await UpdateAsync(owner, second);
        await UpdateAsync(owner, third);
        var question = await TakeAsync(host, horizon, old, device);
        await TellAsync(device, question, "confirm");
        await TellAsync(device, question, "failed", reason: "refused");
        var stopped = (await UpdateOfAsync(host, horizon, third)).State;

        await UpdateAsync(owner, third);
        var asked = (await UpdateOfAsync(host, horizon, third)).State;
        var order = await TakeAsync(host, horizon, second, two);
        await TellAsync(two, order, "downloading", 60);
        await InScreensAsync(host, horizon, db => db.Updates.Where(u => u.ScreenId == second).ExecuteUpdateAsync(
            set => set.SetProperty(u => u.ChangedAt, u => u.ChangedAt.AddMinutes(-6)), TestContext.Current.CancellationToken));
        await TellAsync(two, order, "downloading", 60);
        await TurnAsync(host);

        Assert.Equal((UpdateState.Stopped, UpdateState.Waiting), (stopped, asked));
        Assert.Equal(UpdateFailure.Lost, (await UpdateOfAsync(host, horizon, second)).Failure);
        Assert.Equal(UpdateState.Stopped, (await UpdateOfAsync(host, horizon, third)).State);
    }

    [Theory]
    [InlineData(false, 1, UpdateFailure.Silent)]
    [InlineData(true, 11, UpdateFailure.Lost)]
    public async Task A_screen_that_does_not_answer_or_does_not_come_back_is_a_failure(bool installing, int minutes, UpdateFailure failure)
    {
        await using var host = await HostAsync(postgres);
        var (horizon, owner, zone) = await ClaireAsync(host);
        var (first, one) = await LatePiAsync(host, owner, "Accueil 1", zone);
        var (second, _) = await LatePiAsync(host, owner, "Accueil 2", zone);
        await UpdateAllAsync(owner);
        if (installing)
        {
            await TellAsync(one, await TakeAsync(host, horizon, first, one), "installing");
        }

        await SilenceAsync(host, horizon, TimeSpan.FromMinutes(minutes));

        Assert.Equal((UpdateState.Failed, failure), ((await UpdateOfAsync(host, horizon, first)).State, (await UpdateOfAsync(host, horizon, first)).Failure!.Value));
        Assert.Equal(UpdateState.Stopped, (await UpdateOfAsync(host, horizon, second)).State);
    }

    [Fact]
    public async Task A_screen_gone_before_its_turn_is_left_aside_and_the_next_one_goes()
    {
        await using var host = await HostAsync(postgres);
        var (horizon, owner, zone) = await ClaireAsync(host);
        var (first, one) = await LatePiAsync(host, owner, "Accueil 1", zone);
        var (second, _) = await LatePiAsync(host, owner, "Accueil 2", zone);
        var (third, _) = await LatePiAsync(host, owner, "Accueil 3", zone);
        await UpdateAllAsync(owner);
        await InScreensAsync(host, horizon, db => db.Contacts.Where(c => c.ScreenId == second).ExecuteUpdateAsync(
            set => set.SetProperty(c => c.LastSeenAt, c => c.LastSeenAt!.Value.AddHours(-1)), TestContext.Current.CancellationToken));

        await BeatAsync(one, "raspberry", New);
        await TurnAsync(host);
        var page = await PageAsync(owner, "/settings/updates");

        Assert.Equal(UpdateState.Sent, (await UpdateOfAsync(host, horizon, third)).State);
        Assert.Equal("Offline", LineOf(page, second));
        Assert.Contains("À mettre à jour quand l’écran reviendra.", page, StringComparison.Ordinal);
        Assert.Equal("Current", LineOf(page, first));
    }

    [Fact]
    public async Task Android_9_to_11_is_told_first_left_out_of_all_and_does_not_hold_the_others()
    {
        await using var host = await HostAsync(postgres);
        var (horizon, owner, zone) = await ClaireAsync(host);
        var (old, device) = await LateAndroidAsync(host, owner, "Accueil 1", zone, "confirm", "Android 9");
        var (other, _) = await LatePiAsync(host, owner, "Accueil 2", zone);

        var page = await PageAsync(owner, "/settings/updates");
        var warned = await TextAsync(await UpdateAsync(owner, old));
        var untouched = await CommandsAsync(host, horizon);
        var sent = await UpdateAsync(owner, old, confirmed: true);
        await UpdateAsync(owner, other);
        var waits = (await UpdateOfAsync(host, horizon, other)).State;
        await TellAsync(device, await TakeAsync(host, horizon, old, device), "confirm");
        var asking = await PageAsync(owner, "/settings/updates");
        await SilenceAsync(host, horizon, TimeSpan.FromDays(2));

        Assert.Contains("Android 9 à 11 : la mise à jour n’est pas automatique", page, StringComparison.Ordinal);
        Assert.Contains("Tout mettre à jour (1)", page, StringComparison.Ordinal);
        Assert.Contains("Envoyer quand même", warned, StringComparison.Ordinal);
        Assert.Empty(untouched);
        Assert.Equal($"/settings/updates?started=1&screen={old}", sent.Headers.Location?.PathAndQuery);
        Assert.Equal(UpdateState.Waiting, waits);
        Assert.Equal(("ToConfirm", "Downloading"), (LineOf(asking, old), LineOf(asking, other)));
        Assert.Equal(UpdateFailure.Unanswered, (await UpdateOfAsync(host, horizon, old)).Failure);
    }

    [Fact]
    public async Task Update_all_takes_an_old_android_only_when_ticked()
    {
        await using var host = await HostAsync(postgres);
        var (horizon, owner, zone) = await ClaireAsync(host);
        var (old, _) = await LateAndroidAsync(host, owner, "Accueil 1", zone, "confirm", "Android 9");
        var (_, _) = await LatePiAsync(host, owner, "Accueil 2", zone);

        var window = await PageAsync(owner, "/settings/updates?all=true");
        await UpdateAllAsync(owner);
        var without = await InScreensAsync(host, horizon, db => db.Updates.CountAsync(TestContext.Current.CancellationToken));
        await UpdateAllAsync(owner, old);

        Assert.Contains($"name=\"Pick\" value=\"{old}\"", window, StringComparison.Ordinal);
        Assert.Equal(1, without);
        Assert.Equal(UpdateState.Waiting, (await UpdateOfAsync(host, horizon, old)).State);
    }

    [Fact]
    public async Task The_panel_is_closed_from_any_page_and_what_goes_on_stays_in_the_tab()
    {
        await using var host = await HostAsync(postgres);
        var (_, owner, zone) = await ClaireAsync(host);
        var (first, _) = await LatePiAsync(host, owner, "Accueil 1", zone);
        await LatePiAsync(host, owner, "Accueil 2", zone);
        await UpdateAllAsync(owner);

        var home = await PageAsync(owner, "/media");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await AccountsHost.FormTokenAsync(owner, "/media"),
            ["returnUrl"] = "//autre.test",
        });
        var closed = await owner.PostAsync(new Uri("/settings/updates/close", UriKind.Relative), form, TestContext.Current.CancellationToken);

        Assert.Contains("update-tray", home, StringComparison.Ordinal);
        Assert.Equal((HttpStatusCode.Redirect, "/settings/updates"), (closed.StatusCode, closed.Headers.Location?.OriginalString));
        Assert.DoesNotContain("update-tray", await PageAsync(owner, "/media"), StringComparison.Ordinal);
        Assert.Equal("Downloading", LineOf(await PageAsync(owner, "/settings/updates"), first));
    }
}
