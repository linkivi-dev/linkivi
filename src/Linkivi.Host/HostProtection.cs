using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

namespace Linkivi.Host;

/// <summary>
/// Protections of the server as a whole: the HTTPS proxy in front of it, and a limit on form
/// posts per visitor (sign-in attempts, e-mail requests).
/// </summary>
internal static class HostProtection
{
    public static void AddHostProtection(this WebApplicationBuilder builder)
    {
        builder.Services.Configure<ForwardedHeadersOptions>(options =>
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

        var postsPerMinute = builder.Configuration.GetValue("Platform:PostsPerMinute", 30);
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                HttpMethods.IsPost(http.Request.Method)
                    ? RateLimitPartition.GetFixedWindowLimiter(
                        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions { PermitLimit = postsPerMinute, Window = TimeSpan.FromMinutes(1) })
                    : RateLimitPartition.GetNoLimiter("read"));
        });
    }
}
