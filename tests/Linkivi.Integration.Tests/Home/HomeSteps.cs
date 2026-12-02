using System.Text.RegularExpressions;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Home;

/// <summary>What the home tests set up and read.</summary>
internal static partial class HomeSteps
{
    /// <summary>The page without its bold and small parts, spaces folded: « <b>Hall</b> ne répond plus » reads « Hall ne répond plus ».</summary>
    public static string Flat(string html) => Spaces().Replace(Emphasis().Replace(html, ""), " ");

    /// <summary>A form of <paramref name="page"/> sent to <paramref name="target"/>, with the token of the page.</summary>
    public static async Task<HttpResponseMessage> PostFromAsync(HttpClient client, string page, string handler, string target)
    {
        var token = await AccountsHost.FormTokenAsync(client, page);
        return await client.PostAsync(
            new Uri(target, UriKind.Relative),
            new FormUrlEncodedContent([new("_handler", handler), new("__RequestVerificationToken", token)]),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Today in the company's time zone.</summary>
    public static async Task<DateOnly> TodayAsync(AccountsHost host, Guid organization)
    {
        var name = await InAsync(host, organization, db => db.Organizations.Select(o => o.TimeZone).SingleAsync(TestContext.Current.CancellationToken));
        var zone = TimeZoneInfo.FindSystemTimeZoneById(name);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
    }

    /// <summary>The content of <paramref name="media"/> in the draft is shown until <paramref name="to"/>, included.</summary>
    public static Task PeriodAsync(AccountsHost host, Guid organization, Guid playlist, Guid media, DateOnly to) =>
        InPlaylistsAsync(host, organization, async db =>
        {
            foreach (var item in await db.Items.Where(i => i.PlaylistId == playlist).ToListAsync(TestContext.Current.CancellationToken))
            {
                if (Applications.Read(item.Application, item.Settings) is { } settings && settings.MediaId == media)
                {
                    item.Settings = Applications.Write(settings with { To = to });
                }
            }

            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

    [GeneratedRegex(@"</?(b|small)>")]
    private static partial Regex Emphasis();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
