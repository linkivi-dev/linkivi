using System.Globalization;
using Linkivi.Accounts.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Playlists;
using Linkivi.Playlists.Picked;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Playlists.PickedSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>Rule 135 of applications.md: what someone saves at the very moment a copy gets ready is neither refused nor lost.</summary>
public class PickedSaveTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Settings_read_before_the_copy_and_saved_after_it_are_kept()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (horizon, id, waiting, version) = await WaitingAsync(host);
        await using var scope = await EditingAsync(host, horizon);
        var settings = Applications.Read(waiting.Application, waiting.Settings)! with { Plays = 2 };

        await SettledAsync(host, horizon);
        var saved = await scope.ServiceProvider.GetRequiredService<PlaylistEditor>().SaveAsync(id, waiting.Id, version, settings, 0, Ct);
        await scope.ServiceProvider.GetRequiredService<PickedCopies>().JoinAsync([settings.MediaId], Ct);

        Assert.Equal(PlaylistOutcome.Done, saved);
        await PlaysTwiceAsync(host, horizon, id, waiting);
    }

    [Fact]
    public async Task A_copy_ready_while_a_change_is_being_saved_does_not_refuse_it()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (horizon, id, waiting, version) = await WaitingAsync(host);
        await using var scope = await EditingAsync(host, horizon);

        var saved = await scope.ServiceProvider.GetRequiredService<PlaylistChanges>().ApplyAsync(id, version, async (_, items) =>
        {
            var held = Applications.Read(items[0].Application, items[0].Settings)!;
            items[0].Settings = Applications.Write(held with { Plays = 2 });
            items[0].DurationSeconds *= 2;
            await SettledAsync(host, horizon);
            return PlaylistOutcome.Done;
        }, cancellationToken: Ct);

        Assert.Equal(PlaylistOutcome.Done, saved);
        await PlaysTwiceAsync(host, horizon, id, waiting);
    }

    /// <summary>A list whose only video is still being copied, and its version.</summary>
    private static async Task<(Guid Organization, Guid Playlist, PlaylistItem Waiting, uint Version)> WaitingAsync(AccountsHost host)
    {
        var (client, horizon, id) = await ReadyAsync(host);
        using var added = await PickAsync(client, id, "video", ImmichVideo);
        var version = await VersionAsync(host, horizon, id);
        var waiting = Assert.Single(await ItemsAsync(host, horizon, id));
        Assert.Equal(0, waiting.DurationSeconds);
        return (horizon, id, waiting, uint.Parse(version, CultureInfo.InvariantCulture));
    }

    private static async Task<AsyncServiceScope> EditingAsync(AccountsHost host, Guid organization)
    {
        var scope = host.Request();
        var member = (await FilesAsync(host, organization))[0].RequestedBy;
        await scope.ServiceProvider.GetRequiredService<IActingPerson>().EnterAsync(member, organization, Ct);
        return scope;
    }

    private static async Task PlaysTwiceAsync(AccountsHost host, Guid organization, Guid playlist, PlaylistItem waiting)
    {
        var file = Assert.Single(await FilesAsync(host, organization));
        var after = Assert.Single(await ItemsAsync(host, organization, playlist));
        var settings = Applications.Read(after.Application, after.Settings)!;
        Assert.NotEqual(MediaOf(waiting), MediaOf(after));
        Assert.Equal(file.MediaId, MediaOf(after));
        Assert.Equal(2, settings.Plays);
        Assert.True(after.DurationSeconds >= 2 && after.DurationSeconds % 2 == 0);
    }
}
