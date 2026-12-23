using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Linkivi.Monitoring.Errors;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Linkivi.Monitoring.Deploy;

/// <summary>Talks to scripts/linkivi-commande.sh through its local socket, and reads the files where it tells how it goes.</summary>
internal sealed partial class SocketServerCommands(IOptions<MonitoringOptions> options, TimeProvider clock, ILogger<SocketServerCommands> logger) : IServerCommands
{
    /// <summary>A request that has not ended by then was cut, with the server for instance.</summary>
    public static readonly TimeSpan CutAfter = TimeSpan.FromHours(1);

    /// <summary>Taken away from the names of the files, that would be hidden with it.</summary>
    private const string Sources = "/opt/linkivi-src/";

    private const int LogLength = 60_000;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    public bool Installed => File.Exists(options.Value.CommandSocket);

    public async Task<CommandAnswer> SendAsync(ServerAction action, string? version, string password, CancellationToken cancellationToken = default)
    {
        if (password.AsSpan().ContainsAny('\r', '\n', '\0'))
        {
            // It would shift the lines: the server would read it as an action.
            return new CommandAnswer(CommandOutcome.Refused);
        }

        using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        patience.CancelAfter(Patience);
        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(options.Value.CommandSocket), patience.Token).ConfigureAwait(false);
            await using var stream = new NetworkStream(socket);
            await stream.WriteAsync(Encoding.UTF8.GetBytes($"{password}\n{Word(action)}\n{version}\n"), patience.Token).ConfigureAwait(false);
            using var reader = new StreamReader(stream);
            var answer = Read(await reader.ReadLineAsync(patience.Token).ConfigureAwait(false));
            LogAsked(action, version, answer.Outcome);
            return answer;
        }
        catch (Exception error) when (error is SocketException or IOException || (error is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogSilent(error);
            return new CommandAnswer(CommandOutcome.Refused);
        }
    }

    public ServerRun? Last()
    {
        var folder = options.Value.CommandFolder;
        try
        {
            if (JsonSerializer.Deserialize<StateFile>(File.ReadAllText(Path.Combine(folder, "etat.json"))) is not { } state)
            {
                return null;
            }

            var cut = state.EndedAt is null && clock.GetUtcNow() - state.StartedAt > CutAfter;
            var log = File.ReadAllText(Path.Combine(folder, "journal.txt"));
            return new ServerRun(
                state.Action switch { "serveur" => ServerAction.Server, "players" => ServerAction.Players, _ => ServerAction.Restart },
                state.StartedAt, cut ? state.StartedAt + CutAfter : state.EndedAt,
                cut ? RunResult.Failed : state.Result switch
                {
                    "en-cours" => RunResult.Running,
                    "reussi" => RunResult.Succeeded,
                    "version-remise" => RunResult.PutBack,
                    "base-changee" => RunResult.DatabaseChanged,
                    _ => RunResult.Failed,
                },
                File.ReadAllText(Path.Combine(folder, "etape")).Trim(), Clean(log.Length > LogLength ? log[^LogLength..] : log));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    internal static CommandAnswer Read(string? answer) => answer?.Split(' ') switch
    {
        ["lancee"] => new(CommandOutcome.Started),
        ["mot-de-passe", var left] when int.TryParse(left, out var tries) => new(CommandOutcome.WrongPassword, tries),
        ["bloque", var left] when int.TryParse(left, out var minutes) => new(CommandOutcome.Locked, minutes),
        ["occupe"] => new(CommandOutcome.Busy),
        _ => new(CommandOutcome.Refused),
    };

    /// <summary>It is copied for Claude, and ends with the log of Linkivi when a version does not start: cleaned as an error is (rule 35).</summary>
    private static string Clean(string log) => string.Join(
        '\n', Colors().Replace(log, "").Replace(Sources, "", StringComparison.Ordinal).Split('\n').Select(l => Redaction.Text(l.TrimEnd()))).Trim();

    private static string Word(ServerAction action) => action switch
    {
        ServerAction.Server => "serveur",
        ServerAction.Players => "players",
        ServerAction.Restart => "redemarrer",
        _ => throw new ArgumentOutOfRangeException(nameof(action)),
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "The console asked the server for {Action} {Version}: {Outcome}.")]
    private partial void LogAsked(ServerAction action, string? version, CommandOutcome outcome);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The server did not answer to the request of the console.")]
    private partial void LogSilent(Exception error);

    [System.Text.RegularExpressions.GeneratedRegex(@"\x1b\[[0-9;]*m")]
    private static partial System.Text.RegularExpressions.Regex Colors();

    private sealed record StateFile(
        [property: JsonPropertyName("action"), JsonRequired] string Action,
        [property: JsonPropertyName("debut"), JsonRequired] DateTimeOffset StartedAt,
        [property: JsonPropertyName("fin")] DateTimeOffset? EndedAt,
        [property: JsonPropertyName("resultat"), JsonRequired] string Result);
}
