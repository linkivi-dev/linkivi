using Linkivi.Media.Contracts;

namespace Linkivi.Integration.Tests.Media;

/// <summary>A copy running (medias.md, rule 26): its progress, and « Annuler » until it is over.</summary>
public class LibraryCopyRunsTests
{
    [Fact]
    public void A_running_copy_says_how_far_it_is_and_is_forgotten_once_over()
    {
        var (runs, id) = (new LibraryCopyRuns(), Guid.NewGuid());
        var before = runs.PercentOf(id);
        using (runs.Begin(id, TestContext.Current.CancellationToken))
        {
            runs.ProgressOf(id)!.Report(0.429);
            Assert.Equal(42, runs.PercentOf(id));
            runs.ProgressOf(id)!.Report(1.2);
            Assert.Equal(100, runs.PercentOf(id));
        }

        Assert.Null(before);
        Assert.Null(runs.PercentOf(id));
        Assert.Null(runs.ProgressOf(id));
    }

    [Fact]
    public void A_copy_is_stopped_while_it_runs_and_never_once_over()
    {
        var (runs, stopped, done) = (new LibraryCopyRuns(), Guid.NewGuid(), Guid.NewGuid());
        using var first = runs.Begin(stopped, TestContext.Current.CancellationToken);
        using var second = runs.Begin(done, TestContext.Current.CancellationToken);

        Assert.True(runs.Cancel(stopped));
        Assert.True(first.Token.IsCancellationRequested);
        Assert.True(runs.Cancelled(stopped));
        Assert.False(first.TryEnd());
        Assert.True(second.TryEnd());
        Assert.False(runs.Cancel(done));
        Assert.False(second.Token.IsCancellationRequested);
        Assert.False(runs.Cancel(Guid.NewGuid()));
    }
}
