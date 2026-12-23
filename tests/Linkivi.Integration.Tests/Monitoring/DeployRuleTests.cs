using System.Diagnostics;
using System.Net.Sockets;
using Linkivi.Monitoring;
using Linkivi.Monitoring.Deploy;
using Linkivi.Screens.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Linkivi.Monitoring.Deploy.GitHubReleaseSource;

namespace Linkivi.Integration.Tests.Monitoring;

/// <summary>What may be deployed, and the talk with the server's script (administration.md, rules 36 to 38; ADR 0050).</summary>
public class DeployRuleTests
{
    private const string Password = "un-bon-secret-42";
    private static readonly string Commit = new('a', 40);

    [Fact]
    public void The_changes_are_the_pull_requests_merged_since_the_version_in_place()
    {
        CommitLine[] commits =
        [
            Line("ddddddd1", "Merge pull request #14 from linkivi-dev/claude/quatorze\n\nRanger les écrans", "ccccccc1", "eeeeeee1"),
            Line("eeeeeee1", "Un commit de la PR 14", "bbbbbbb1"),
            Line("ccccccc1", "Garder une zone repliée (#13)", "bbbbbbb1"),
            Line("bbbbbbb1", "Merge pull request #12 from linkivi-dev/claude/douze\n\nDéjà en place", "aaaaaaa1"),
        ];

        var (since, whole) = Changes(commits, "bbbbbbb");
        var (none, latest) = Changes(commits, "ddddddd");
        var (all, known) = Changes(commits, "0000000");

        Assert.Equal([new(14, "Ranger les écrans"), new(13, "Garder une zone repliée")], since);
        Assert.True(whole && latest);
        Assert.Empty(none);
        Assert.Equal((3, false), (all.Count, known));
    }

    [Theory]
    [InlineData("1.0.421", "1.0.421", "1.0.428", true, false, "1.0.421")]
    [InlineData("1.0.457", "1.0.428", "1.0.428", false, true, "Android 1.0.457, Raspberry Pi 1.0.428")]
    [InlineData("1.0.457", "1.0.428", "1.0.440", true, true, "Android 1.0.457, Raspberry Pi 1.0.428")]
    [InlineData("1.0.99", null, "1.0.100", true, false, "Android 1.0.99")]
    [InlineData("1.0.428", "1.0.428", "1.0.428", false, false, "1.0.428")]
    [InlineData("1.0.428", "1.0.428", null, false, false, "1.0.428")]
    [InlineData(null, null, "1.0.428", true, false, "")]
    public void A_player_newer_than_the_one_that_is_ready_stays(string? android, string? raspberry, string? ready, bool newer, bool older, string served)
    {
        var plan = new PlayerPlan(new PlayerDownloads(android, raspberry), ready);

        Assert.Equal((newer, older, served), (plan.IsNewer, plan.IsOlder, plan.Served));
        Assert.Equal(older ? android : ready, plan.After(android));
    }

    [Fact]
    public async Task The_script_takes_only_three_actions_with_the_right_password_and_locks_after_five_errors()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The script runs on the server.");
        using var server = new ScriptServer();

        Assert.Equal(new CommandAnswer(CommandOutcome.Started), await server.SendAsync(ServerAction.Server, Commit, Password));
        Assert.Equal(new CommandAnswer(CommandOutcome.Started), await server.SendAsync(ServerAction.Restart, null, Password));
        Assert.Equal(new CommandAnswer(CommandOutcome.Refused), await server.SendAsync(ServerAction.Server, "main; reboot", Password));
        Assert.Equal(new CommandAnswer(CommandOutcome.Refused), await server.SendAsync(ServerAction.Restart, null, Password + "\nserveur"));
        for (var left = 4; left > 0; left--)
        {
            Assert.Equal(new CommandAnswer(CommandOutcome.WrongPassword, left), await server.SendAsync(ServerAction.Restart, null, "un autre mot"));
        }

        Assert.Equal(new CommandAnswer(CommandOutcome.Locked, 15), await server.SendAsync(ServerAction.Restart, null, "un autre mot"));
        Assert.Equal(new CommandAnswer(CommandOutcome.Locked, 15), await server.SendAsync(ServerAction.Restart, null, Password));
        Assert.Equal([$"serveur {Commit}", "redemarrer"], server.Started);
        Assert.Equal((ServerAction.Restart, RunResult.Running), (server.Last!.Action, server.Last.Result));
    }

    [Fact]
    public void The_last_request_is_read_and_one_that_never_ended_counts_as_failed()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var commands = Commands("", folder);
        void Write(DateTimeOffset start, string end, string result) =>
            File.WriteAllText(Path.Combine(folder, "etat.json"), $$"""{"action":"serveur","debut":"{{start:O}}","fin":{{end}},"resultat":"{{result}}"}""");

        var none = commands.Last();
        File.WriteAllText(Path.Combine(folder, "etape"), "compilation\n");
        File.WriteAllText(Path.Combine(folder, "journal.txt"), "\u001b[1;34m== Compilation\u001b[0m\n/opt/linkivi-src/src/A.cs(3,1): error\nHost=db;Password=abc\n");
        Write(DateTimeOffset.UtcNow, "null", "en-cours");
        var running = commands.Last();
        Write(DateTimeOffset.UtcNow.AddHours(-2), "null", "en-cours");
        var cut = commands.Last();
        Write(DateTimeOffset.UtcNow, "\"2026-12-23T21:19:59+00:00\"", "version-remise");
        var back = commands.Last();
        Directory.Delete(folder, recursive: true);

        Assert.Null(none);
        Assert.Equal((ServerAction.Server, RunResult.Running, "compilation", "== Compilation\nsrc/A.cs(3,1): error\nHost=db;Password=***"), (running!.Action, running.Result, running.Step, running.Log));
        Assert.Equal(RunResult.Failed, cut!.Result);
        Assert.Equal((RunResult.PutBack, true), (back!.Result, back.EndedAt is not null));
    }

    private static CommitLine Line(string sha, string message, params string[] parents) => new(sha, new CommitText(message), [.. parents.Select(p => new CommitParent(p))]);

    private static SocketServerCommands Commands(string socket, string folder) => new(
        Options.Create(new MonitoringOptions { CommandSocket = socket, CommandFolder = folder }), TimeProvider.System, NullLogger<SocketServerCommands>.Instance);

    /// <summary>What systemd does on the server: the real script behind a socket, once for each request. Nothing is really started.</summary>
    private sealed class ScriptServer : IDisposable
    {
        private readonly string folder = Directory.CreateTempSubdirectory("linkivi-").FullName;
        private readonly Socket listener = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

        public ScriptServer()
        {
            var starter = Path.Combine(folder, "systemd-run");
            File.WriteAllText(starter, $"#!/bin/bash\nshift 5\necho $* | sed 's/^executer //' >> {folder}/started\n");
            File.WriteAllText(Path.Combine(folder, "systemctl"), "#!/bin/bash\nexit 3\n");
            Bash($"chmod +x {folder}/systemd-run {folder}/systemctl; printf '%s\\n' '{Password}' | openssl passwd -6 -stdin > {folder}/mot-de-passe").WaitForExit();
            listener.Bind(new UnixDomainSocketEndPoint(Path.Combine(folder, "s.sock")));
            listener.Listen();
        }

        public ServerRun? Last => Commands("", folder).Last();

        public string[] Started => File.ReadAllLines(Path.Combine(folder, "started"));

        public async Task<CommandAnswer> SendAsync(ServerAction action, string? version, string password)
        {
            var asked = Commands(Path.Combine(folder, "s.sock"), folder).SendAsync(action, version, password, TestContext.Current.CancellationToken);
            using var stop = new CancellationTokenSource();
            var accepting = listener.AcceptAsync(stop.Token).AsTask();
            if (await Task.WhenAny(asked, accepting) == accepting)
            {
                await using var stream = new NetworkStream(await accepting, ownsSocket: true);
                using var reader = new StreamReader(stream, leaveOpen: true);
                using var script = Bash($"SECRET={folder} SUIVI={folder} GROUPE=$(id -g) PATH={folder}:$PATH bash {Path.Combine(Root(), "scripts", "linkivi-commande.sh")}");
                for (var line = 0; line < 3; line++)
                {
                    await script.StandardInput.WriteLineAsync(await reader.ReadLineAsync(TestContext.Current.CancellationToken));
                }

                script.StandardInput.Close();
                await stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(await script.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken)), TestContext.Current.CancellationToken);
            }

            await stop.CancelAsync();
            return await asked;
        }

        public void Dispose()
        {
            listener.Dispose();
            Directory.Delete(folder, recursive: true);
        }

        private static Process Bash(string command) =>
            Process.Start(new ProcessStartInfo("bash", ["-c", command]) { RedirectStandardInput = true, RedirectStandardOutput = true })!;

        private static string Root()
        {
            var at = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(at.FullName, "Linkivi.slnx")))
            {
                at = at.Parent!;
            }

            return at.FullName;
        }
    }
}
