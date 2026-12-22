using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media;
using Linkivi.Media.Contracts;
using Linkivi.Media.Videos;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Media;

/// <summary>The conversions seen and repaired from the console (administration.md, rules 30 and 31).</summary>
public class VideoConversionTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_failed_video_keeps_its_source_seven_days_and_starts_again()
    {
        var clock = new MovedClock();
        await using var host = Host(await postgres.CreateDatabaseAsync(), clock);
        var (horizon, ids) = await ImportedAsync(host, "broken");
        await ConvertedAsync(host, horizon, ids[0]);

        var failed = Assert.Single((await ReadAsync(host)).Videos);
        var source = Assert.Single(Directory.GetFiles(Work(host)));
        await File.WriteAllBytesAsync(source, FakeVideo("duration=20"), TestContext.Current.CancellationToken);
        var relaunched = await WithAsync(host, c => c.RelaunchAsync(ids[0], TestContext.Current.CancellationToken));
        var video = await ConvertedAsync(host, horizon, ids[0]);

        Assert.Equal((ConversionState.Failed, ConversionFailure.Broken, true, horizon), (failed.State, failed.Failure, failed.CanRelaunch, failed.OrganizationId));
        Assert.True(relaunched);
        Assert.Equal((MediaState.Ready, null, null), (video.State, video.Failure, video.FailedAt));
        await EmptyAsync(host);
    }

    [Fact]
    public async Task After_seven_days_the_source_of_a_failed_video_is_forgotten_then_cleaned()
    {
        var clock = new MovedClock();
        await using var host = Host(await postgres.CreateDatabaseAsync(), clock);
        var (horizon, ids) = await ImportedAsync(host, "broken");
        await ConvertedAsync(host, horizon, ids[0]);
        var before = await ReadAsync(host);

        clock.Offset = IVideoConversions.SourceKept + TimeSpan.FromHours(1);
        var after = await ReadAsync(host);
        var freed = await WithAsync(host, c => c.CleanAsync(TestContext.Current.CancellationToken));

        Assert.Equal((1, 0), (before.Videos.Count, before.ForgottenFiles));
        Assert.Equal((0, 1), (after.Videos.Count, after.ForgottenFiles));
        Assert.Equal(after.ForgottenBytes, freed);
        Assert.Empty(Directory.GetFiles(Work(host)));
    }

    [Fact]
    public async Task A_video_that_no_longer_moves_is_stuck_then_set_aside_and_the_next_one_starts()
    {
        var clock = new MovedClock();
        await using var host = Host(await postgres.CreateDatabaseAsync(), clock);
        var (horizon, ids) = await ImportedAsync(host, "wait=300000", "duration=8");
        await RunningAsync(host, ids[0]);
        var watch = host.Service<IEnumerable<IHostedService>>().OfType<VideoWatch>().Single();

        clock.Offset = IVideoConversions.StuckAfter + TimeSpan.FromMinutes(1);
        await watch.CheckAsync(TestContext.Current.CancellationToken);
        var stuck = (await ReadAsync(host)).Videos;
        clock.Offset = IVideoConversions.SetAsideAfter + TimeSpan.FromMinutes(1);
        await watch.CheckAsync(TestContext.Current.CancellationToken);
        var aside = await ConvertedAsync(host, horizon, ids[0]);
        var next = await ConvertedAsync(host, horizon, ids[1]);

        Assert.Equal([ConversionState.Stuck, ConversionState.Waiting], stuck.Select(v => v.State));
        Assert.Equal((MediaState.Failed, VideoFailure.Stuck), (aside.State, aside.Failure));
        Assert.Equal(MediaState.Ready, next.State);
        Assert.True((await ReadAsync(host)).Videos.Single().CanRelaunch);
    }

    [Fact]
    public async Task The_running_and_the_waiting_videos_can_be_cancelled_then_started_again()
    {
        await using var host = Host(await postgres.CreateDatabaseAsync(), new MovedClock());
        var (horizon, ids) = await ImportedAsync(host, "wait=300000", "duration=8");
        await RunningAsync(host, ids[0]);

        var waiting = await WithAsync(host, c => c.CancelAsync(ids[1], TestContext.Current.CancellationToken));
        var running = await WithAsync(host, c => c.CancelAsync(ids[0], TestContext.Current.CancellationToken));
        var cancelled = (await ReadAsync(host)).Videos;
        var tooLate = await WithAsync(host, c => c.CancelAsync(ids[0], TestContext.Current.CancellationToken));
        var again = await WithAsync(host, c => c.RelaunchAsync(ids[1], TestContext.Current.CancellationToken));
        var video = await ConvertedAsync(host, horizon, ids[1]);

        Assert.True(waiting && running && again);
        Assert.False(tooLate);
        Assert.All(cancelled, v => Assert.Equal((ConversionState.Failed, ConversionFailure.Cancelled, true), (v.State, v.Failure, v.CanRelaunch)));
        Assert.Equal(MediaState.Ready, video.State);
    }

    [Fact]
    public async Task A_stuck_video_started_again_goes_behind_the_waiting_ones()
    {
        await using var host = Host(await postgres.CreateDatabaseAsync(), new MovedClock());
        var (horizon, ids) = await ImportedAsync(host, "wait=300000", "duration=8");
        await RunningAsync(host, ids[0]);

        var relaunched = await WithAsync(host, c => c.RelaunchAsync(ids[0], TestContext.Current.CancellationToken));
        var next = await ConvertedAsync(host, horizon, ids[1]);
        await RunningAsync(host, ids[0]);

        Assert.True(relaunched);
        Assert.Equal(MediaState.Ready, next.State);
    }

    [Fact]
    public async Task A_waiting_video_cancelled_then_started_again_goes_to_the_end_of_the_line()
    {
        var queue = new VideoQueue(TimeProvider.System);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        queue.Enqueue(first);
        queue.Enqueue(second);
        queue.Leave(first);
        queue.Enqueue(first);
        var order = new List<Guid>();

        await foreach (var id in queue.NextAsync(TestContext.Current.CancellationToken))
        {
            order.Add(id);
            if (order.Count == 2)
            {
                break;
            }
        }

        Assert.Equal([second, first], order);
        Assert.Null(queue.WaitingSince(first));
    }

    [Fact]
    public void A_conversion_that_succeeded_can_no_longer_be_stopped_and_a_stopped_one_does_not_succeed()
    {
        var queue = new VideoQueue(TimeProvider.System);
        var id = Guid.NewGuid();
        using var first = queue.Start(id, TestContext.Current.CancellationToken);

        Assert.True(queue.Complete());
        Assert.False(queue.Stop(id, VideoStop.Cancelled));

        queue.Finish();
        using var second = queue.Start(id, TestContext.Current.CancellationToken);

        Assert.True(queue.Stop(id, VideoStop.Cancelled));
        Assert.False(queue.Complete());
    }

    [Fact]
    public async Task The_sources_of_an_erased_client_go_at_once()
    {
        await using var host = Host(await postgres.CreateDatabaseAsync(), new MovedClock());
        var (horizon, ids) = await ImportedAsync(host, "broken", "wait=300000", "duration=8");
        await RunningAsync(host, ids[1]);

        await using (var scope = host.Request())
        {
            foreach (var eraser in scope.ServiceProvider.GetServices<IOrganizationDataEraser>())
            {
                await eraser.EraseAsync(horizon, TestContext.Current.CancellationToken);
            }
        }

        await EmptyAsync(host);
    }

    private static AccountsHost Host(string database, MovedClock clock) => new(database) { Services = s => s.AddSingleton<TimeProvider>(clock) };

    private static async Task<(Guid Organization, IReadOnlyList<Guid> Ids)> ImportedAsync(AccountsHost host, params string[] videos)
    {
        var organization = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var client = await host.SignedInClientAsync(Owner);
        await ImportAsync(client, [.. videos.Select((v, n) => ($"Vidéo {n}.mp4", FakeVideo(v)))]);
        return (organization, await InMediaAsync(host, organization, async db =>
            (IReadOnlyList<Guid>)await db.Items.OrderBy(i => i.Name).Select(i => i.Id).ToListAsync(TestContext.Current.CancellationToken)));
    }

    private static async Task<T> WithAsync<T>(AccountsHost host, Func<IVideoConversions, Task<T>> work)
    {
        await using var scope = host.Request();
        return await work(scope.ServiceProvider.GetRequiredService<IVideoConversions>());
    }

    private static Task<ConversionOverview> ReadAsync(AccountsHost host) => WithAsync(host, c => c.ReadAsync(TestContext.Current.CancellationToken));

    private static async Task RunningAsync(AccountsHost host, Guid id)
    {
        for (var tries = 0; host.Service<VideoQueue>().Running?.Id != id; tries++)
        {
            Assert.True(tries < 100, "The conversion has not started.");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }

    private static string Work(AccountsHost host) => Path.Combine(host.MediaRoot, ".work");

    private static async Task EmptyAsync(AccountsHost host)
    {
        for (var tries = 0; tries < 50 && Directory.GetFiles(Work(host)).Length > 0; tries++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Empty(Directory.GetFiles(Work(host)));
    }
}
