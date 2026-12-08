using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Linkivi.Accounts.Data;

/// <summary>Identity rules from the spec: passwords, lockout, link lifetimes, sessions.</summary>
internal static class IdentitySetup
{
    public const int PasswordMinLength = 8;
    public const int PasswordMaxLength = 128;
    public const string EmailConfirmationProvider = "EmailConfirmation";
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(14);

    public static void AddLinkiviIdentity(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddIdentityCore<Account>(options =>
            {
                options.Password.RequiredLength = PasswordMinLength;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 1;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;
                options.User.RequireUniqueEmail = true;
                options.User.AllowedUserNameCharacters = "";
                options.SignIn.RequireConfirmedEmail = true;
                options.Tokens.EmailConfirmationTokenProvider = EmailConfirmationProvider;
            })
            .AddEntityFrameworkStores<AccountsDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddTokenProvider<EmailConfirmationTokenProvider>(EmailConfirmationProvider)
            .AddPasswordValidator<MaxLengthPasswordValidator>();

        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(1));
        services.Configure<EmailConfirmationTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(24));
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);

        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.ConfigureApplicationCookie(cookie =>
        {
            cookie.Cookie.Name = "linkivi.session";
            cookie.Cookie.HttpOnly = true;
            cookie.Cookie.SameSite = SameSiteMode.Lax;
            cookie.ExpireTimeSpan = SessionLifetime;
            cookie.SlidingExpiration = true;
            cookie.LoginPath = "/login";
            cookie.AccessDeniedPath = "/organizations";

            // The session is checked at every request, but only a page renews its cookie: a renewed cookie forbids the
            // browser to keep the response, and pictures (media, thumbnails) must stay in its cache.
            cookie.Events.OnValidatePrincipal = async context =>
            {
                await SecurityStampValidator.ValidatePrincipalAsync(context).ConfigureAwait(false);
                context.ShouldRenew &= RenewsSession(context.Request);
            };
            cookie.Events.OnCheckSlidingExpiration = context =>
            {
                context.ShouldRenew &= RenewsSession(context.Request);
                return Task.CompletedTask;
            };
        });

        services.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
            .Configure<IHostEnvironment>((cookie, environment) => cookie.Cookie.SecurePolicy = environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always);

        services.AddDataProtection().PersistKeysToDbContext<AccountsDbContext>().SetApplicationName("linkivi");
    }

    /// <summary>A form sent, or a page asked for: anything but a picture, a video or data read by a script.</summary>
    internal static bool RenewsSession(HttpRequest request) =>
        !HttpMethods.IsGet(request.Method) || request.Headers.Accept.Any(a => a?.Contains("text/html", StringComparison.OrdinalIgnoreCase) == true);
}

/// <summary>Verification links live 24 hours, password links 1 hour: two providers, two lifetimes.</summary>
internal sealed class EmailConfirmationTokenProvider(
    IDataProtectionProvider dataProtectionProvider,
    IOptions<EmailConfirmationTokenProviderOptions> options,
    ILogger<DataProtectorTokenProvider<Account>> logger)
    : DataProtectorTokenProvider<Account>(dataProtectionProvider, options, logger);

internal sealed class EmailConfirmationTokenProviderOptions : DataProtectionTokenProviderOptions
{
    public EmailConfirmationTokenProviderOptions() => Name = IdentitySetup.EmailConfirmationProvider;
}

internal sealed class MaxLengthPasswordValidator : IPasswordValidator<Account>
{
    public Task<IdentityResult> ValidateAsync(UserManager<Account> manager, Account user, string? password) =>
        Task.FromResult(password is { Length: > IdentitySetup.PasswordMaxLength }
            ? IdentityResult.Failed(new IdentityError { Code = "PasswordTooLong", Description = "Password is too long." })
            : IdentityResult.Success);
}
