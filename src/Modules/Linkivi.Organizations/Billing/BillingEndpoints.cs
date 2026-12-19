using System.Globalization;
using System.Net;
using Linkivi.Accounts.Contracts;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Linkivi.Organizations.Billing;

/// <summary>The notices of Stripe (ADR 0038), and the payment page of the fake provider, mapped only with « Billing:Source » = « Fake ».</summary>
internal static class BillingEndpoints
{
    public const string NoticePath = "/billing/stripe";

    public static void Map(IEndpointRouteBuilder endpoints, bool fake)
    {
        endpoints.MapPost(NoticePath, async (HttpContext http, IPaymentProvider provider, SubscriptionSync sync, IPaymentKeys keys, CancellationToken cancellationToken) =>
        {
            using var reader = new StreamReader(http.Request.Body);
            var body = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            if (await provider.ReadNoticeAsync(body, http.Request.Headers["Stripe-Signature"].FirstOrDefault(), cancellationToken).ConfigureAwait(false) is not { } id)
            {
                return Results.BadRequest();
            }

            await keys.NoticeReceivedAsync(cancellationToken).ConfigureAwait(false);

            if (await provider.ReadAsync(id, cancellationToken).ConfigureAwait(false) is { } snapshot)
            {
                await sync.ApplyAsync(snapshot, cancellationToken).ConfigureAwait(false);
            }

            return Results.Ok();
        }).AllowAnonymous().DisableAntiforgery().WithMetadata(WithoutSignedInPerson.Instance);

        if (!fake)
        {
            return;
        }

        endpoints.MapGet(FakePaymentProvider.CheckoutPath + "{token}", (string token, IPaymentProvider provider) =>
            ((FakePaymentProvider)provider).Checkout(token) is { } request
                ? Results.Content(FakePage(token, request), "text/html; charset=utf-8")
                : Results.NotFound());
        endpoints.MapPost(FakePaymentProvider.CheckoutPath + "{token}", async (string token, IPaymentProvider provider, SubscriptionSync sync, CancellationToken cancellationToken) =>
        {
            var fakeProvider = (FakePaymentProvider)provider;
            if (fakeProvider.Checkout(token) is not { } request || fakeProvider.Pay(token) is not { } snapshot)
            {
                return Results.NotFound();
            }

            await sync.ApplyAsync(snapshot, cancellationToken).ConfigureAwait(false);
            return Results.Redirect(request.SuccessUrl.ToString());
        }).DisableAntiforgery();
    }

    /// <summary>A bare page standing for Stripe's: what is bought, « S'abonner » and « Retour ».</summary>
    private static string FakePage(string token, CheckoutRequest request)
    {
        var price = request.Price;
        var amount = Subscription.PeriodPrice(price.MonthlyPrice, price.Period, price.AnnualFreeMonths) * price.Screens;
        var what = WebUtility.HtmlEncode(string.Create(CultureInfo.InvariantCulture,
            $"{price.Plan} · {price.Screens} · {amount:0.00} CHF / {(price.Period == BillingPeriod.Yearly ? "year" : "month")}"));
        var action = WebUtility.HtmlEncode(FakePaymentProvider.CheckoutPath + token);
        var back = WebUtility.HtmlEncode(request.CancelUrl.PathAndQuery);
        return $"""
            <!doctype html><html lang="fr"><head><meta charset="utf-8"><title>Fake payment</title></head>
            <body style="font-family:system-ui;max-width:420px;margin:48px auto">
            <h1 style="font-size:20px">Fake payment</h1><p data-fake-checkout>{what}</p>
            <form method="post" action="{action}"><button type="submit">S'abonner</button></form>
            <p><a href="{back}">Retour</a></p></body></html>
            """;
    }
}
