namespace Linkivi.Monitoring.Deploy;

/// <summary>The only three things the page may ask of the server (administration.md, rule 36; ADR 0050).</summary>
public enum ServerAction
{
    Server,
    Players,
    Restart,
}

public enum CommandOutcome
{
    Started,

    /// <summary>The password is not the one of the server; <see cref="CommandAnswer.Number"/> tries are left.</summary>
    WrongPassword,

    /// <summary>Too many wrong passwords: nothing is accepted for <see cref="CommandAnswer.Number"/> minutes.</summary>
    Locked,

    /// <summary>Another request is still running.</summary>
    Busy,

    /// <summary>The server did not answer, or did not understand.</summary>
    Refused,
}

public sealed record CommandAnswer(CommandOutcome Outcome, int Number = 0);

public enum RunResult
{
    Running,
    Succeeded,
    Failed,

    /// <summary>The new version did not answer: the server put the former one back.</summary>
    PutBack,

    /// <summary>The new version did not answer, but it changed the database: nothing was put back.</summary>
    DatabaseChanged,
}

/// <summary>The last request, as the server tells it; <paramref name="Step"/> is the one under way, or the last one.</summary>
public sealed record ServerRun(ServerAction Action, DateTimeOffset StartedAt, DateTimeOffset? EndedAt, RunResult Result, string Step, string Log);

/// <summary>Asks the server to deploy or to restart: Linkivi itself has no right to do it, the server checks the password (ADR 0050).</summary>
internal interface IServerCommands
{
    /// <summary>False until installer-commande.sh was run on the server.</summary>
    bool Installed { get; }

    /// <param name="action">What is asked.</param>
    /// <param name="version">The commit to deploy, for <see cref="ServerAction.Server"/> only.</param>
    /// <param name="password">The deployment password: passed on, never kept.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<CommandAnswer> SendAsync(ServerAction action, string? version, string password, CancellationToken cancellationToken = default);

    ServerRun? Last();
}

/// <summary>The answers a test chooses (Monitoring:Source = Fake).</summary>
internal sealed class FakeServerCommands(TimeProvider clock) : IServerCommands
{
    public const string Password = "un-bon-secret-42";

    public bool Installed { get; set; } = true;

    public ServerRun? Run { get; set; }

    public List<(ServerAction Action, string? Version)> Asked { get; } = [];

    public Task<CommandAnswer> SendAsync(ServerAction action, string? version, string password, CancellationToken cancellationToken = default)
    {
        if (password != Password)
        {
            return Task.FromResult(new CommandAnswer(CommandOutcome.WrongPassword, 4));
        }

        Asked.Add((action, version));
        Run = new ServerRun(action, clock.GetUtcNow(), null, RunResult.Running, "", "");
        return Task.FromResult(new CommandAnswer(CommandOutcome.Started));
    }

    public ServerRun? Last() => Run;
}
