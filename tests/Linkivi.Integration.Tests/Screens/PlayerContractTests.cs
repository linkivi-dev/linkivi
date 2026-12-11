using System.Text.Json;
using System.Text.Json.Nodes;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>
/// The player contract kept in the repository is the one the server serves (ADR 0010): any change
/// shows in the pull request. After a wanted change, run this test once with LINKIVI_UPDATE_CONTRACT=1.
/// </summary>
public class PlayerContractTests(PostgresFixture postgres)
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    [Fact]
    public async Task The_player_contract_in_the_repository_is_the_one_served()
    {
        await using var host = new HostFactory(await postgres.CreateDatabaseAsync());
        var served = Normalize(await host.CreateClient().GetStringAsync(new Uri("/openapi/player-v1.json", UriKind.Relative), TestContext.Current.CancellationToken));
        var path = Path.Combine(RepositoryRoot(), "contracts", "player-v1.json");
        if (Environment.GetEnvironmentVariable("LINKIVI_UPDATE_CONTRACT") == "1")
        {
            await File.WriteAllTextAsync(path, served, TestContext.Current.CancellationToken);
        }

        Assert.True(File.Exists(path), "contracts/player-v1.json is missing.");
        Assert.Equal(Normalize(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)), served);
        Assert.Contains("/api/player/v1/heartbeat", served, StringComparison.Ordinal);
        Assert.DoesNotContain("/media/{id}/thumbnail", served, StringComparison.Ordinal);
    }

    /// <summary>Same text on Windows and Linux: the descriptions built on Windows end their lines with « \r\n », inside the JSON strings too.</summary>
    private static string Normalize(string json) =>
        JsonNode.Parse(json)!.ToJsonString(Indented).Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\\r\\n", "\\n", StringComparison.Ordinal) + "\n";

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Linkivi.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("Linkivi.slnx not found above the test folder.");
    }
}
