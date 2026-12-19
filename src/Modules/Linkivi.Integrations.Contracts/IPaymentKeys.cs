namespace Linkivi.Integrations.Contracts;

/// <summary>
/// Stripe as the console plugged it (administration.md, rule 19; ADR 0038): the secret key, the signing secret of the webhook Linkivi
/// created, and the customer portal's configuration. The server's configuration wins when it gives the keys.
/// </summary>
public interface IPaymentKeys
{
    /// <summary>Null while Stripe is not plugged: « Choisir une offre » keeps « Contacter Linkivi ».</summary>
    Task<PaymentKeys?> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Stripe sent a signed notice: shown as « Dernière notification reçue » in the console.</summary>
    Task NoticeReceivedAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// The keys in effect. <see cref="Account"/> names the Stripe account and its mode (« acct_1Q…:test »): the products and the tax rate
/// created at Stripe belong to it. <see cref="PortalConfiguration"/> is null when the server's configuration gives the keys.
/// </summary>
public sealed record PaymentKeys(string SecretKey, string SigningSecret, string Account, bool Live, string? PortalConfiguration)
{
    /// <summary>Never the secrets.</summary>
    public override string ToString() => $"{nameof(PaymentKeys)} {{ Account = {Account} }}";
}
