using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Linkivi.Canva.Contracts;
using Linkivi.Integrations.Contracts;

namespace Linkivi.Canva;

/// <summary>
/// The designs and their exports in Canva Connect (ADR 0036): <c>/designs</c>, <c>/exports</c>, and the refresh of the access token, whose
/// refresh token Canva replaces each time. Never tried with a real account yet (verifications-reelles.md).
/// </summary>
internal sealed partial class WebCanvaProvider : ICanvaDesignSource
{
    /// <summary>The files of an export are heavier and slower than the calls: a client of their own, without the short timeout.</summary>
    private static readonly HttpClient Files = new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = TimeSpan.FromMinutes(10) };

    public async Task<CanvaTokens?> RefreshAsync(ProviderCredentials credentials, string refreshToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Api}/oauth/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["refresh_token"] = refreshToken }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{credentials.ClientId}:{credentials.ClientSecret}")));
        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized)
        {
            LogRefused(logger, "/oauth/token", (int)response.StatusCode);
            return null;
        }

        response.EnsureSuccessStatusCode();
        using var tokens = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false), cancellationToken: cancellationToken).ConfigureAwait(false);
        var root = tokens.RootElement;
        return Text(root, "access_token") is { } access && Text(root, "refresh_token") is { } refresh
            ? new CanvaTokens(access, refresh, TimeSpan.FromSeconds(root.TryGetProperty("expires_in", out var life) && life.TryGetInt32(out var seconds) ? seconds : 3600))
            : throw new HttpRequestException("Canva gave no token.");
    }

    public async Task<IReadOnlyList<CanvaDesign>> ListAsync(string access, string? search, CancellationToken cancellationToken)
    {
        var query = $"/designs?limit={ICanvaDesigns.MaxDesigns}&sort_by=modified_descending"
            + (string.IsNullOrWhiteSpace(search) ? "" : $"&query={Uri.EscapeDataString(search.Trim()[..Math.Min(search.Trim().Length, 255)])}");
        using var json = await CallAsync(HttpMethod.Get, query, access, null, cancellationToken).ConfigureAwait(false);
        return json is not null && json.RootElement.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray().Select(Design).OfType<CanvaDesign>().ToList()
            : [];
    }

    public async Task<CanvaDesign?> FindAsync(string access, string designId, CancellationToken cancellationToken)
    {
        using var json = await CallAsync(HttpMethod.Get, $"/designs/{Uri.EscapeDataString(designId)}", access, null, cancellationToken).ConfigureAwait(false);
        return json is not null && json.RootElement.TryGetProperty("design", out var design) ? Design(design) : null;
    }

    public async Task<string> StartExportAsync(string access, CanvaDesign design, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(design);
        object format = design.Kind == CanvaDesignKind.Video
            ? new { type = "mp4", quality = design.Height > design.Width ? "vertical_1080p" : "horizontal_1080p" }
            : new { type = "png" };
        using var json = await CallAsync(HttpMethod.Post, "/exports", access, JsonContent.Create(new { design_id = design.Id, format }), cancellationToken).ConfigureAwait(false);
        return json is not null && json.RootElement.TryGetProperty("job", out var job) && Text(job, "id") is { } id
            ? id
            : throw new HttpRequestException("Canva refused the export.");
    }

    public async Task<CanvaJob> JobAsync(string access, string jobId, CancellationToken cancellationToken)
    {
        using var json = await CallAsync(HttpMethod.Get, $"/exports/{Uri.EscapeDataString(jobId)}", access, null, cancellationToken).ConfigureAwait(false);
        if (json is null || !json.RootElement.TryGetProperty("job", out var job))
        {
            return new CanvaJob(CanvaJobState.Failed, []);
        }

        return Text(job, "status") switch
        {
            "success" => new CanvaJob(CanvaJobState.Done, job.TryGetProperty("urls", out var urls) && urls.ValueKind == JsonValueKind.Array
                ? urls.EnumerateArray().Select(u => u.GetString()).OfType<string>().ToList() : []),
            "failed" => new CanvaJob(CanvaJobState.Failed, [], job.TryGetProperty("error", out var error) && Text(error, "code") is "license_required" or "approval_required"),
            _ => new CanvaJob(CanvaJobState.Running, []),
        };
    }

    public async Task<Stream> DownloadAsync(string address, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new HttpRequestException("Canva gave an address that is not https.");
        }

        using var response = await Files.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var file = new FileStream(Path.GetTempFileName(), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        try
        {
            await response.Content.CopyToAsync(file, cancellationToken).ConfigureAwait(false);
            file.Position = 0;
            return file;
        }
        catch
        {
            await file.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>A call with the access token: null for « not found », <see cref="CanvaAccessException"/> when the token is refused.</summary>
    private async Task<JsonDocument?> CallAsync(HttpMethod method, string path, string access, HttpContent? content, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, Api + path) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        switch (response.StatusCode)
        {
            case HttpStatusCode.NotFound:
                return null;
            case HttpStatusCode.Unauthorized:
                throw new CanvaAccessException("Canva refused the access token.");
            case HttpStatusCode.Forbidden:
                LogRefused(logger, path, 403);
                return null;
        }

        response.EnsureSuccessStatusCode();
        return await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false), cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// A design as Canva lists it. Canva gives no size for a design: the thumbnail's gives its shape. It names no video type either
    /// (« design_types »): every design of Canva Connect is exported as images until a real account shows how to tell a video.
    /// </summary>
    private static CanvaDesign? Design(JsonElement item)
    {
        if (Text(item, "id") is not { } id)
        {
            return null;
        }

        var thumbnail = item.TryGetProperty("thumbnail", out var t) && t.ValueKind == JsonValueKind.Object ? t : default;
        var types = item.TryGetProperty("design_types", out var d) && d.ValueKind == JsonValueKind.Array ? d.EnumerateArray().Select(x => x.GetString()).ToList() : [];
        return new CanvaDesign(
            id,
            Text(item, "title") ?? id,
            types.Contains("presentation") ? CanvaDesignKind.Presentation : CanvaDesignKind.Other,
            item.TryGetProperty("page_count", out var pages) && pages.TryGetInt32(out var count) ? Math.Max(1, count) : 1,
            Number(thumbnail, "width"),
            Number(thumbnail, "height"),
            Text(thumbnail, "url"));
    }

    private static int Number(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : 0;
}
