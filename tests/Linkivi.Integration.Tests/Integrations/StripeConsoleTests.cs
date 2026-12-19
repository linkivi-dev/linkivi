using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Integrations;
using Linkivi.Integrations.Contracts;
using Linkivi.Integrations.Payments;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Integrations.IntegrationSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Integrations;

/// <summary>Stripe set in Console › Intégrations (administration.md, rule 19; facturation.md, rule 16), with the fake Stripe.</summary>
public class StripeConsoleTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Only_the_secret_key_is_typed_and_saving_creates_the_webhook_and_the_portal_with_the_secrets_protected()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        var before = await ReadKeysAsync(host);

        var publishable = await TextAsync(await StripeAsync(team, "save", "pk_test_51Horizon"));
        var refused = await TextAsync(await StripeAsync(team, "save", "sk_test_refuse"));
        var tested = await TextAsync(await StripeAsync(team, "test", "sk_test_51Horizon"));
        using var saved = await StripeAsync(team, "save", "sk_test_51Horizon");
        var list = await PageAsync(team, Where(saved));
        var keys = await ReadKeysAsync(host);
        var (row, events) = await RowAsync(host, "stripe");

        Assert.Null(before);
        Assert.Contains("data-stripe-result=\"Publishable\"", publishable, StringComparison.Ordinal);
        Assert.Contains("data-stripe-result=\"Refused\"", refused, StringComparison.Ordinal);
        Assert.Contains("data-stripe-result=\"Accepted\"", tested, StringComparison.Ordinal);
        Assert.DoesNotContain("sk_test_51Horizon", tested, StringComparison.Ordinal);
        Assert.Equal($"{Page}?done=plugged&key=stripe", Where(saved));
        Assert.Contains("data-block=\"Payment\"", list, StringComparison.Ordinal);
        Assert.Contains("data-stripe-mode=\"test\"", list, StringComparison.Ordinal);
        Assert.Equal(new PaymentKeys("sk_test_51Horizon", FakeStripeAccount.Signing, "acct_fake:test", false, row!.PortalId), keys);
        Assert.NotNull(row.WebhookId);
        Assert.NotNull(row.PortalId);
        Assert.DoesNotContain("sk_test_51Horizon", row.Secret, StringComparison.Ordinal);
        Assert.NotEqual(FakeStripeAccount.Signing, row.SigningSecret);
        Assert.Equal((FakeStripeAccount.AccountId, false), (row.ClientId, row.Live));
        Assert.Equal([ProviderAction.Plugged, ProviderAction.WebhookCreated], events.Select(e => e.Action).Order());
    }

    [Fact]
    public async Task Another_account_or_mode_waits_for_no_running_subscription_and_unplugging_too()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        using var _ = await StripeAsync(team, "save", "sk_test_51Horizon");
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var subscription = await RunningSubscriptionAsync(host, horizon);

        var live = await TextAsync(await StripeAsync(team, "save", "sk_live_51Horizon"));
        var other = await TextAsync(await StripeAsync(team, "test", "sk_test_other"));
        using var sameAccount = await StripeAsync(team, "save", "sk_test_51Renewed");
        var unplugBlocked = await PageAsync(team, $"{Page}?unplug=stripe");
        await InAsync(host, horizon, db => db.Subscriptions.Where(s => s.Id == subscription)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.State, SubscriptionState.Ended), Token));
        using var moved = await StripeAsync(team, "save", "sk_live_51Horizon");
        var movedKeys = await ReadKeysAsync(host);
        using var unplugged = await UnplugAsync(team);
        var (row, events) = await RowAsync(host, "stripe");

        Assert.Contains("data-stripe-result=\"Blocked\"", live, StringComparison.Ordinal);
        Assert.Contains("data-stripe-result=\"Blocked\"", other, StringComparison.Ordinal);
        Assert.Equal($"{Page}?done=saved&key=stripe", Where(sameAccount));
        Assert.Contains("data-unplug-blocked", unplugBlocked, StringComparison.Ordinal);
        Assert.Equal($"{Page}?done=saved&key=stripe", Where(moved));
        Assert.Equal(("acct_fake:live", true), (movedKeys!.Account, movedKeys.Live));
        Assert.Equal($"{Page}?done=unplugged&key=stripe", Where(unplugged));
        Assert.Null(row);
        Assert.Null(await ReadKeysAsync(host));
        Assert.Equal(2, events.Count(e => e.Action == ProviderAction.WebhookCreated));
        Assert.Contains(events, e => e.Action == ProviderAction.Unplugged);
    }

    [Fact]
    public async Task The_keys_of_the_server_win_over_the_console()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync(),
            ("Stripe:SecretKey", "sk_live_server"), ("Stripe:WebhookSecret", "whsec_server"));
        var team = await host.SignedInClientAsync(Team);

        var window = await PageAsync(team, $"{Page}?plug=stripe");
        var keys = await ReadKeysAsync(host);

        Assert.Contains("Stripe__SecretKey", window, StringComparison.Ordinal);
        Assert.DoesNotContain("sk_live_server", window, StringComparison.Ordinal);
        Assert.Equal(new PaymentKeys("sk_live_server", "whsec_server", "server:live", true, null), keys);
    }

    [Fact]
    public async Task A_forged_notice_is_refused_and_a_received_one_is_noted_in_the_window()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        using var _ = await StripeAsync(team, "save", "sk_test_51Horizon");

        using var forged = await NoticeAsync(host, "wrong");
        var (unsigned, _) = await RowAsync(host, "stripe");
        await using (var scope = host.Request())
        {
            await scope.ServiceProvider.GetRequiredService<IPaymentKeys>().NoticeReceivedAsync(Token);
        }

        var window = await PageAsync(team, $"{Page}?plug=stripe");
        var (row, _) = await RowAsync(host, "stripe");

        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        Assert.Null(unsigned!.LastNoticeAt);
        Assert.NotNull(row!.LastNoticeAt);
        Assert.Contains("data-stripe-facts", window, StringComparison.Ordinal);
    }

    private static Task<PaymentKeys?> ReadKeysAsync(AccountsHost host) => ReadKeysAsync(host.Request());

    private static async Task<PaymentKeys?> ReadKeysAsync(AsyncServiceScope scope)
    {
        await using (scope)
        {
            return await scope.ServiceProvider.GetRequiredService<IPaymentKeys>().GetAsync(Token);
        }
    }

    /// <summary>« Tester » or « Enregistrer » in the window of Stripe, with the secret key typed.</summary>
    private static async Task<HttpResponseMessage> StripeAsync(HttpClient team, string action, string secret)
    {
        var path = $"{Page}?plug=stripe";
        var token = await AccountsHost.FormTokenAsync(team, path);
        using var form = new MultipartFormDataContent
        {
            { new StringContent("stripe"), "_handler" },
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent(action), "Do" },
            { new StringContent(secret), "Secret" },
        };
        return await team.PostAsync(new Uri(path, UriKind.Relative), form, Token);
    }

    private static async Task<HttpResponseMessage> UnplugAsync(HttpClient team)
    {
        var path = $"{Page}?unplug=stripe";
        var token = await AccountsHost.FormTokenAsync(team, path);
        using var form = new MultipartFormDataContent
        {
            { new StringContent("unplug-stripe"), "_handler" },
            { new StringContent(token), "__RequestVerificationToken" },
        };
        return await team.PostAsync(new Uri(path, UriKind.Relative), form, Token);
    }

    private static async Task<HttpResponseMessage> NoticeAsync(AccountsHost host, string signature)
    {
        using var content = new StringContent("sub_unknown");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(BillingEndpoints.NoticePath, UriKind.Relative)) { Content = content };
        request.Headers.Add("Stripe-Signature", signature);
        return await host.CreateClient().SendAsync(request, Token);
    }

    private static Task<Guid> RunningSubscriptionAsync(AccountsHost host, Guid organization) => InAsync(host, organization, async db =>
    {
        var subscription = new Subscription
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = organization,
            CustomerId = "cus_horizon",
            ProviderId = "sub_horizon",
            Plan = Plan.Essential,
            State = SubscriptionState.Active,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        db.Subscriptions.Add(subscription);
        await db.SaveChangesAsync(Token);
        return subscription.Id;
    });
}
