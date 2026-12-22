using System.Text.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media.Contracts;

namespace Linkivi.Integration.Tests.Media;

/// <summary>The copies into the library read as copies.js does, and the forms of the panel posted as a browser does (medias.md, rule 26).</summary>
internal static class LibraryCopySteps
{
    private static readonly string[] UnderWay = [nameof(LibraryCopyStep.Preparing), nameof(LibraryCopyStep.Copying), nameof(LibraryCopyStep.Converting)];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<List<(Guid Id, string Step, string Label, int? Percent)>> CopiesAsync(HttpClient client)
    {
        using var json = JsonDocument.Parse(await client.GetStringAsync(new Uri(ILibraryCopies.Path, UriKind.Relative), Ct));
        return json.RootElement.EnumerateArray().Select(c => (
            c.GetProperty("id").GetGuid(), c.GetProperty("step").GetString()!, c.GetProperty("label").GetString()!,
            c.GetProperty("percent").ValueKind == JsonValueKind.Null ? (int?)null : c.GetProperty("percent").GetInt32())).ToList();
    }

    /// <summary>The copies once one of them satisfies <paramref name="there"/> (10 seconds at most).</summary>
    public static async Task<(Guid Id, string Step, string Label, int? Percent)> CopyAsync(
        HttpClient client, Func<(Guid Id, string Step, string Label, int? Percent), bool> there)
    {
        for (var tries = 0; ; tries++)
        {
            var copies = await CopiesAsync(client);
            if (copies.Any(there) || tries > 100)
            {
                return copies.First(there);
            }

            await Task.Delay(100, Ct);
        }
    }

    /// <summary>Waits until no copy is under way any more (10 seconds at most).</summary>
    public static async Task EndedAsync(HttpClient client)
    {
        for (var tries = 0; tries < 100 && (await CopiesAsync(client)).Any(c => UnderWay.Contains(c.Step)); tries++)
        {
            await Task.Delay(100, Ct);
        }
    }

    /// <summary>« Annuler » (« {id}/cancel ») or « Fermer le suivi » (« close »), from the page <paramref name="from"/>.</summary>
    public static async Task<HttpResponseMessage> ActAsync(HttpClient client, string act, string from)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await AccountsHost.FormTokenAsync(client, from),
            ["returnUrl"] = from,
        });
        return await client.PostAsync(new Uri($"{ILibraryCopies.Path}/{act}", UriKind.Relative), form, Ct);
    }
}
