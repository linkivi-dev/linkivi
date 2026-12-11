using System.Globalization;
using System.Net;
using System.Text.Json;
using Linkivi.Weather.Contracts;
using Microsoft.Extensions.Options;

namespace Linkivi.Weather;

/// <summary>
/// MET Norway and Nominatim on the web (ADR 0030): https only, a User-Agent with a contact, gzip, a time limit and a size limit; MET Norway's
/// « Expires » and « Last-Modified » are kept so that a forecast is read again only when it changed.
/// </summary>
internal sealed class WebWeatherSource : IWeatherSource, IPlaceSource, IDisposable
{
    public const int MaxBytes = 2 * 1024 * 1024;

    private const string Forecasts = "https://api.met.no/weatherapi/locationforecast/2.0/compact";

    private const string Places = "https://nominatim.openstreetmap.org/search";

    private readonly HttpClient client;
    private readonly TimeSpan timeout;

    public WebWeatherSource(IOptions<WeatherOptions> options)
    {
        timeout = TimeSpan.FromSeconds(Math.Max(1, options.Value.TimeoutSeconds));
        client = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = timeout,
            AllowAutoRedirect = false,
        })
        { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(options.Value.UserAgent);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    public async Task<WeatherReading?> ReadAsync(double latitude, double longitude, DateTimeOffset? lastModified, CancellationToken cancellationToken)
    {
        var address = new Uri(string.Create(CultureInfo.InvariantCulture, $"{Forecasts}?lat={latitude:0.####}&lon={longitude:0.####}"));
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.IfModifiedSince = lastModified;
        if (await SendAsync(request, cancellationToken).ConfigureAwait(false) is not { } answer)
        {
            return null;
        }

        var (status, body, expires, modified) = answer;

        if (status == HttpStatusCode.NotModified)
        {
            return new WeatherReading([], expires, lastModified, NotModified: true);
        }

        return MetNorwayParser.Parse(body) is { } hours ? new WeatherReading(hours, expires, modified) : null;
    }

    public async Task<IReadOnlyList<WeatherPlace>?> SearchAsync(string query, string language, CancellationToken cancellationToken)
    {
        var address = new Uri($"{Places}?format=jsonv2&addressdetails=1&limit=8&featureType=settlement&accept-language={language}&q={Uri.EscapeDataString(query)}");
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        return await SendAsync(request, cancellationToken).ConfigureAwait(false) is { Status: HttpStatusCode.OK } answer ? NominatimParser.Parse(answer.Body) : null;
    }

    public void Dispose() => client.Dispose();

    private async Task<(HttpStatusCode Status, byte[] Body, DateTimeOffset? Expires, DateTimeOffset? Modified)?> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
            if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.NotModified) || response.Content.Headers.ContentLength > MaxBytes)
            {
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false);
            var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, limit.Token).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > MaxBytes)
                {
                    return null;
                }

                buffer.Write(chunk, 0, read);
            }

            return (response.StatusCode, buffer.ToArray(), response.Content.Headers.Expires, response.Content.Headers.LastModified);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }
}

/// <summary>Reads Nominatim's « jsonv2 » answer: the name of each place, its region and country, its point.</summary>
internal static class NominatimParser
{
    public static IReadOnlyList<WeatherPlace>? Parse(ReadOnlySpan<byte> json)
    {
        try
        {
            var reader = new Utf8JsonReader(json);
            using var document = JsonDocument.ParseValue(ref reader);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var places = new List<WeatherPlace>();
            foreach (var place in document.RootElement.EnumerateArray())
            {
                var name = Text(place, "name");
                if (string.IsNullOrWhiteSpace(name) || !Degrees(place, "lat", out var latitude) || !Degrees(place, "lon", out var longitude))
                {
                    continue;
                }

                var address = place.TryGetProperty("address", out var a) ? a : default;
                var region = string.Join(", ", new[] { Text(address, "state") ?? Text(address, "county"), Text(address, "country") }
                    .Where(t => !string.IsNullOrWhiteSpace(t) && t != name));
                places.Add(new WeatherPlace(name, region, latitude, longitude));
            }

            return places;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool Degrees(JsonElement element, string name, out double degrees)
    {
        degrees = 0;
        return Text(element, name) is { } text && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out degrees);
    }
}
