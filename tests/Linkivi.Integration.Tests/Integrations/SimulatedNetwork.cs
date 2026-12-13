using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace Linkivi.Integration.Tests.Integrations;

/// <summary>The providers' side of the network: what Linkivi asked, and the answer the test gives.</summary>
internal sealed class SimulatedNetwork : HttpMessageHandler
{
    /// <summary>An answer in JSON.</summary>
    public static HttpResponseMessage Json(object body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    /// <summary>An expiry ten minutes away, for an identity token.</summary>
    public static string Later => DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);

    public Func<HttpRequestMessage, HttpResponseMessage> Answer { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

    public List<Dictionary<string, string>> Forms { get; } = [];

    public List<(string Address, string? Authorization)> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add((request.RequestUri!.ToString(), request.Headers.Authorization?.ToString()));
        if (request.Content is FormUrlEncodedContent content)
        {
            var form = QueryHelpers.ParseQuery(await content.ReadAsStringAsync(cancellationToken));
            Forms.Add(form.ToDictionary(f => f.Key, f => f.Value.ToString()));
        }

        return Answer(request);
    }
}
