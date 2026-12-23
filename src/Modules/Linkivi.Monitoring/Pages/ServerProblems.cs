using Linkivi.Monitoring.Health;
using Linkivi.Ui;

namespace Linkivi.Monitoring.Pages;

/// <summary>The red lights of the last check, worded as on « État du serveur ».</summary>
internal sealed class ServerProblems(HealthChecker checker, HealthWords words, TimeProvider clock) : IServerProblems
{
    public IReadOnlyList<ServerProblem>? Read() =>
        checker.Last is not { } last || clock.GetUtcNow() - last.At >= HealthChecker.SilentAfter ? null
            : [.. HealthRules.Points(last).Where(p => p.Level == HealthLevel.Problem).Select(p => new ServerProblem(words.Point(p.Key, last), Link(p.Key)))];

    private static string Link(HealthKey key) => key == HealthKey.Deployment ? HealthPage.Link("deploy=progress") : HealthCards.Link(HealthCards.Of(key));
}
