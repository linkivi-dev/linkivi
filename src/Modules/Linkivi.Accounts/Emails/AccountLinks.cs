using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Linkivi.Accounts.Emails;

/// <summary>
/// Absolute links put in e-mails. They start with the server's public address
/// (<c>Platform:PublicUrl</c>), never with the Host header a visitor sends, so that a forged request
/// cannot make Linkivi e-mail a link to another site. Only local work falls back to the request.
/// </summary>
public sealed class AccountLinks(IConfiguration configuration, IHostEnvironment environment, IHttpContextAccessor http)
{
    public const string PublicUrlKey = "Platform:PublicUrl";

    public Uri VerifyEmail(Guid accountId, string code) => Build("/verify-email", accountId, code);

    public Uri ResetPassword(Guid accountId, string code) => Build("/reset-password", accountId, code);

    public Uri Invitation(Guid invitationId, string code) => Build("/invitation", invitationId, code, "id");

    /// <summary>A page of the application, for an e-mail that only points to it.</summary>
    public Uri Page(string path) => new(PublicOrigin().TrimEnd('/') + path);

    private Uri Build(string path, Guid id, string code, string idName = "account")
    {
        var query = QueryString.Create(new Dictionary<string, string?> { [idName] = id.ToString(), ["code"] = code });
        return new Uri(PublicOrigin().TrimEnd('/') + path + query);
    }

    private string PublicOrigin()
    {
        if (configuration[PublicUrlKey] is { Length: > 0 } configured)
        {
            return configured;
        }

        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                $"{PublicUrlKey} is missing: set Platform__PublicUrl to the server's public address (https://…).");
        }

        var request = http.HttpContext?.Request
            ?? throw new InvalidOperationException("Links are built while answering a request.");
        return $"{request.Scheme}://{request.Host}{request.PathBase}";
    }
}
