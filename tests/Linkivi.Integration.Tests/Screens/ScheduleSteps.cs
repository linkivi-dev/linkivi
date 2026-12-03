using System.Globalization;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Screens;
using Linkivi.Screens.Pages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>People scheduling publications on the Screens page, and the background service reaching their moment.</summary>
internal static class ScheduleSteps
{
    /// <summary>The company time zone given at sign-up.</summary>
    public static TimeZoneInfo Zone(string timeZone) => TimeZoneInfo.FindSystemTimeZoneById(timeZone);

    /// <summary>Tomorrow, at a whole minute.</summary>
    public static DateTimeOffset Tomorrow()
    {
        var at = DateTimeOffset.UtcNow.AddDays(1);
        return new DateTimeOffset(at.Year, at.Month, at.Day, at.Hour, at.Minute, 0, TimeSpan.Zero);
    }

    public static Task<HttpResponseMessage> ScheduleAsync(HttpClient client, DateTimeOffset at, TimeZoneInfo zone) =>
        PostAsync(client, "/screens?schedule=new", "schedule-publication",
            ("Input.Day", ScheduleMoment.Day(at, zone)), ("Input.Time", ScheduleMoment.Time(at, zone)));

    public static Task<HttpResponseMessage> MoveAsync(HttpClient client, Guid publication, DateTimeOffset at, TimeZoneInfo zone) =>
        PostAsync(client, $"/screens?schedule={publication}", "schedule-publication",
            ("Input.Day", ScheduleMoment.Day(at, zone)), ("Input.Time", ScheduleMoment.Time(at, zone)));

    public static Task<HttpResponseMessage> CancelAsync(HttpClient client, Guid publication) =>
        PostAsync(client, "/screens", $"cancel-publication-{publication:N}");

    /// <summary>« Publier maintenant » of the banner.</summary>
    public static Task<HttpResponseMessage> PublishNowAsync(HttpClient client, Guid publication) =>
        PostAsync(client, "/screens", $"publish-now-{publication:N}");

    /// <summary>The publication the redirection after « Programmer » names.</summary>
    public static Guid PublicationOf(HttpResponseMessage response)
    {
        var location = response.Headers.Location?.PathAndQuery ?? throw new InvalidOperationException($"Nothing scheduled: {response.StatusCode}.");
        return Guid.Parse(location[(location.IndexOf("publication=", StringComparison.Ordinal) + 12)..], CultureInfo.InvariantCulture);
    }

    /// <summary>The background service, as if <paramref name="now"/> had come.</summary>
    public static async Task<int> RunAsync(AccountsHost host, DateTimeOffset now)
    {
        await using var scope = host.Request();
        return await scope.ServiceProvider.GetRequiredService<ScheduledPublisher>().RunDueAsync(now, TestContext.Current.CancellationToken);
    }

    public static Task<ScheduledPublication> PublicationAsync(AccountsHost host, Guid organization, Guid id) =>
        InScreensAsync(host, organization, db => db.Publications.AsNoTracking().SingleAsync(p => p.Id == id, TestContext.Current.CancellationToken));

    public static Task<Guid?> ScheduledForAsync(AccountsHost host, Guid organization, Guid screen) =>
        InScreensAsync(host, organization, async db =>
            (await db.Screens.AsNoTracking().SingleAsync(s => s.Id == screen, TestContext.Current.CancellationToken)).ScheduledPublicationId);

    public static int CountOf(string text, string page) => (page.Length - page.Replace(text, "", StringComparison.Ordinal).Length) / text.Length;

    public static Task<List<string>> JournalAsync(AccountsHost host, Guid organization) =>
        InAsync(host, organization, db => db.JournalEntries.OrderBy(e => e.At).Select(e => e.Action.ToString()).ToListAsync(TestContext.Current.CancellationToken));
}
