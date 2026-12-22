using Linkivi.Google;
using Linkivi.Google.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Google.GoogleDriveTests;
using static Linkivi.Integration.Tests.Google.GoogleSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Google;

/// <summary>The copies of a Google Drive content that do not all end well (applications.md, rules 130 to 130 quater): the others always join it.</summary>
public class GoogleDriveCopyTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_download_cut_on_the_last_file_lets_the_others_play_and_can_be_asked_again()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var google = host.Service<FakeGoogleFiles>();
        google.Drive.Cut["drive-plan"] = true;
        var (owner, horizon, list, content) = await PlacedAsync(host, Files);
        var problems = (await FinishedAsync(host, horizon)).Select(c => c.Problem);
        var cut = await DriveAsync(host, horizon, list);

        // The list hears about a failed copy just after it is marked failed.
        for (var tries = 0; cut.Files.All(f => f.Pages.Count == 0) && tries < 100; tries++)
        {
            await Task.Delay(100, Ct);
            cut = await DriveAsync(host, horizon, list);
        }

        google.Drive.Cut.Clear();
        using var again = await SaveAsync(host, owner, horizon, list, content, Files, Files, ("act", "update"));
        await FinishedAsync(host, horizon);
        var whole = await DriveAsync(host, horizon, list);

        Assert.Equal([GoogleCopyProblem.None, GoogleCopyProblem.None, GoogleCopyProblem.Down], problems);
        Assert.Equal([1, 1, 0], cut.Files.Select(f => f.Pages.Count));
        Assert.Equal([1, 1, 2], whole.Files.Select(f => f.Pages.Count));
    }

    [Fact]
    public async Task The_others_join_when_the_last_copy_is_given_up_without_the_member_who_asked()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (_, horizon, list, _) = await PlacedAsync(host, Files);
        var last = await PreparingAsync(host, horizon, list, "drive-plan");

        await using (var scope = host.Request())
        {
            scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);
            await scope.ServiceProvider.GetRequiredService<GoogleCopyRun>().FailAsync(last, GoogleCopyProblem.Refused, Ct);
        }

        Assert.Equal([1, 1, 0], (await DriveAsync(host, horizon, list)).Files.Select(f => f.Pages.Count));
    }

    [Fact]
    public async Task Removing_the_file_still_copied_lets_those_already_there_join_at_once()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, Files);
        await PreparingAsync(host, horizon, list, "drive-visit");
        string[] kept = ["drive-front", "drive-plan"];

        using var saved = await SaveAsync(host, owner, horizon, list, content, kept, kept);
        var settings = await DriveAsync(host, horizon, list);
        var page = await PageAsync(owner, $"/playlists/{list}");

        Assert.Equal($"/playlists/{list}?done=Saved", Where(saved));
        Assert.Equal([("drive-front", 1), ("drive-plan", 2)], settings.Files.Select(f => (f.FileId, f.Pages.Count)));
        Assert.DoesNotContain("Préparation", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_file_whose_update_was_refused_is_taken_again_once_it_changes_in_Google()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var google = host.Service<FakeGoogleFiles>();
        var (_, horizon, list, _) = await PlacedAsync(host, Files);
        google.Drive.Refused["drive-front"] = true;
        google.Change("drive-front", FakeGoogleFiles.Changed.AddDays(3));
        await FollowAsync(host, horizon);
        await FinishedAsync(host, horizon);

        await FollowAsync(host, horizon);
        var still = await FinishedAsync(host, horizon);
        google.Drive.Refused.Clear();
        google.Change("drive-front", DateTimeOffset.UtcNow.AddMinutes(1));
        await FollowAsync(host, horizon);
        var copies = await FinishedAsync(host, horizon);
        var settings = await DriveAsync(host, horizon, list);

        Assert.Equal((4, 5), (still.Count, copies.Count));
        Assert.Equal((copies[^1].Id, null), (settings.Files[0].CopyId, settings.Files[0].UpdateId));
    }

    /// <summary>The content as while its first copies are made: this file still running, the others done and waiting for it. Gives its copy.</summary>
    private static async Task<Guid> PreparingAsync(AccountsHost host, Guid horizon, Guid list, string file)
    {
        await InGoogleAsync(host, horizon, db => db.Copies.Where(c => c.FileId == file).ExecuteUpdateAsync(s => s.SetProperty(c => c.State, GoogleCopyState.Running), Ct));
        var settings = await DriveAsync(host, horizon, list);
        var waiting = Applications.Write(settings with { Files = [.. settings.Files.Select(f => f with { CopiedAt = null, Pages = [] })] });
        await InPlaylistsAsync(host, horizon, db => db.Items.ExecuteUpdateAsync(s => s.SetProperty(i => i.Settings, waiting), Ct));
        return settings.Files.Single(f => f.FileId == file).CopyId;
    }
}
