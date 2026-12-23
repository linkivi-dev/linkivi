using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Linkivi.Monitoring.Deploy;

/// <summary>Reads the public repository on GitHub, without an account: 60 calls an hour, so an answer is kept for five minutes.</summary>
internal sealed partial class GitHubReleaseSource(
    IHttpClientFactory clients, IOptions<MonitoringOptions> options, TimeProvider clock, ILogger<GitHubReleaseSource> logger) : IReleaseSource, IDisposable
{
    public const string Client = "GitHub";
    private const string Workflow = "ci.yml";
    private static readonly TimeSpan Kept = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan KeptWhenFresh = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim one = new(1);
    private (Release? Release, DateTimeOffset At)? known;

    public async Task<Release?> ReadAsync(string current, bool fresh, CancellationToken cancellationToken = default)
    {
        await one.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = clock.GetUtcNow();
            if (known is not { } last || now - last.At >= (fresh ? KeptWhenFresh : Kept))
            {
                known = last = (await FetchAsync(current, cancellationToken).ConfigureAwait(false), now);
            }

            return last.Release;
        }
        catch (Exception error) when (error is HttpRequestException or JsonException || (error is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogUnread(error);
            known = (null, clock.GetUtcNow());
            return null;
        }
        finally
        {
            one.Release();
        }
    }

    public void Dispose() => one.Dispose();

    /// <summary>
    /// Goes back along the main branch itself, from its head to the version in place: each step is a pull request that was merged. The
    /// commits of the pull requests are on the side.
    /// </summary>
    internal static (IReadOnlyList<ReleaseChange> Changes, bool IsWhole) Changes(IReadOnlyList<CommitLine> commits, string current)
    {
        var known = commits.ToDictionary(c => c.Sha);
        var changes = new List<ReleaseChange>();
        var at = commits.Count > 0 ? commits[0] : null;
        while (at is not null)
        {
            if (current.Length >= 7 && at.Sha.StartsWith(current, StringComparison.Ordinal))
            {
                return (changes, true);
            }

            if (Change(at.Commit.Message) is { } change)
            {
                changes.Add(change);
            }

            at = at.Parents.Count > 0 ? known.GetValueOrDefault(at.Parents[0].Sha) : null;
        }

        return (changes, false);
    }

    private static ReleaseChange? Change(string message)
    {
        var lines = message.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return lines.Length == 0 ? null
            : Merge().Match(lines[0]) is { Success: true } merge ? new(int.Parse(merge.Groups[1].Value, null), lines.Length > 1 ? lines[1] : lines[0])
            : Squash().Match(lines[0]) is { Success: true } squash ? new(int.Parse(squash.Groups[2].Value, null), squash.Groups[1].Value)
            : null;
    }

    private async Task<Release?> FetchAsync(string current, CancellationToken cancellationToken)
    {
        using var http = clients.CreateClient(Client);
        var root = $"https://api.github.com/repos/{options.Value.Repository}";
        async Task<T> GetAsync<T>(string path) => await http.GetFromJsonAsync<T>(new Uri(root + path), cancellationToken).ConfigureAwait(false) ?? throw new JsonException();

        var commits = await GetAsync<List<CommitLine>>("/commits?sha=main&per_page=100").ConfigureAwait(false);
        if (commits.Count == 0)
        {
            return null;
        }

        var head = commits[0].Sha;
        var latest = await GetAsync<RunPage>($"/actions/workflows/{Workflow}/runs?branch=main&event=push&head_sha={head}&per_page=1").ConfigureAwait(false);
        var green = await GetAsync<RunPage>($"/actions/workflows/{Workflow}/runs?branch=main&event=push&status=success&per_page=1").ConfigureAwait(false);
        var (changes, whole) = Changes(commits, current);
        return new Release(
            head,
            latest.Runs is not [{ Status: "completed" } run, ..] ? ReleaseChecks.Running : run.Conclusion == "success" ? ReleaseChecks.Passed : ReleaseChecks.Failed,
            changes, whole, green.Runs is [var last, ..] ? $"1.0.{last.Number}" : null);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The versions to deploy could not be read on GitHub.")]
    private partial void LogUnread(Exception error);

    [GeneratedRegex(@"^Merge pull request #(\d+) ")]
    private static partial Regex Merge();

    [GeneratedRegex(@"^(.+) \(#(\d+)\)$")]
    private static partial Regex Squash();

    internal sealed record CommitLine(
        [property: JsonPropertyName("sha"), JsonRequired] string Sha,
        [property: JsonPropertyName("commit"), JsonRequired] CommitText Commit,
        [property: JsonPropertyName("parents"), JsonRequired] IReadOnlyList<CommitParent> Parents);

    internal sealed record CommitText([property: JsonPropertyName("message"), JsonRequired] string Message);

    internal sealed record CommitParent([property: JsonPropertyName("sha"), JsonRequired] string Sha);

    private sealed record RunPage([property: JsonPropertyName("workflow_runs"), JsonRequired] IReadOnlyList<RunLine> Runs);

    private sealed record RunLine(
        [property: JsonPropertyName("run_number"), JsonRequired] int Number,
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("conclusion")] string? Conclusion);
}
