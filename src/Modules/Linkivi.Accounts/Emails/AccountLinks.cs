using Microsoft.AspNetCore.Http;

namespace Linkivi.Accounts.Emails;

/// <summary>Absolute links put in e-mails, built from the address the person is using.</summary>
public sealed class AccountLinks(IHttpContextAccessor http)
{
    public Uri VerifyEmail(Guid accountId, string code) => Build("/verify-email", accountId, code);

    public Uri ResetPassword(Guid accountId, string code) => Build("/reset-password", accountId, code);

    private Uri Build(string path, Guid accountId, string code)
    {
        var request = http.HttpContext?.Request
            ?? throw new InvalidOperationException("Links are built while answering a request.");
        var query = QueryString.Create(new Dictionary<string, string?> { ["account"] = accountId.ToString(), ["code"] = code });
        return new Uri($"{request.Scheme}://{request.Host}{request.PathBase}{path}{query}");
    }
}
