using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Linkivi.Google.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Linkivi.Google;

/// <summary>
/// The Drive API (v3), the Slides API (v1) and the Sheets API (v4, <see cref="GoogleSheetFormat"/>) on the web (ADR 0043 to 0045). The image of a slide is limited by Google to 60 a minute per account:
/// Google asking to slow down is waited for, in the background copy only. Never tried with a real account yet (verifications-reelles.md).
/// </summary>
internal sealed partial class WebGoogleFiles : IGoogleFileSource, IDisposable
{
    private const string Drive = "https://www.googleapis.com/drive/v3/files/";

    private const string Slides = "https://slides.googleapis.com/v1/presentations/";

    private const string Sheets = "https://sheets.googleapis.com/v4/spreadsheets/";

    /// <summary>The kinds of files Linkivi reads, by Google's own type.</summary>
    private static readonly Dictionary<string, GoogleFileKind> Kinds = new()
    {
        ["application/vnd.google-apps.presentation"] = GoogleFileKind.Slides,
        ["application/vnd.google-apps.spreadsheet"] = GoogleFileKind.Sheets,
        ["application/vnd.google-apps.document"] = GoogleFileKind.Docs,
    };

    /// <summary>A thumbnail is small: more is not one.</summary>
    private const long MaxThumbnailBytes = 5 * 1024 * 1024;

    private const int MaxWaits = 6;

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);

    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(1);

    /// <summary>Google converts a document while Linkivi waits, and gives 10 MB at most.</summary>
    private static readonly TimeSpan ExportTimeout = TimeSpan.FromMinutes(3);

    private const long MaxExportBytes = 20 * 1024 * 1024;

    private readonly HttpClient client;
    private readonly HttpClient exports;
    private readonly GoogleFileDownload download = new();
    private readonly ILogger<WebGoogleFiles> logger;

    public WebGoogleFiles(IOptions<GoogleOptions> options, ILogger<WebGoogleFiles> logger)
    {
        this.logger = logger;
        client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(Math.Max(1, options.Value.TimeoutSeconds)),
        };
        exports = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = ExportTimeout,
            MaxResponseContentBufferSize = MaxExportBytes,
        };
    }

    public async Task<DateTimeOffset?> ChangedAsync(string access, string fileId, CancellationToken cancellationToken) =>
        await MetadataAsync(access, fileId, cancellationToken).ConfigureAwait(false) is { } file ? file.Changed : null;

    public async Task<GoogleFound?> FindAsync(string access, string fileId, CancellationToken cancellationToken)
    {
        if (await MetadataAsync(access, fileId, cancellationToken).ConfigureAwait(false) is not { } file)
        {
            return null;
        }

        if (file.Kind == GoogleFileKind.Drive)
        {
            return DriveFormats.Read(fileId, file.Name, file.Changed, file.Type, file.Read);
        }

        if (file.Kind == GoogleFileKind.Docs)
        {
            return new GoogleFound(fileId, file.Name, file.Changed, GoogleFileKind.Docs);
        }

        if (file.Kind == GoogleFileKind.Sheets)
        {
            return await TabsAsync(access, fileId, cancellationToken).ConfigureAwait(false) is { } tabs
                ? new GoogleFound(fileId, file.Name, file.Changed, GoogleFileKind.Sheets) { Tabs = tabs.Select(t => t.Tab).ToList() }
                : null;
        }

        if (await GetAsync(access, $"{Slides}{Uri.EscapeDataString(fileId)}?fields=pageSize,slides(objectId,slideProperties(isSkipped))", cancellationToken)
                .ConfigureAwait(false) is not { } deck)
        {
            return null;
        }

        return ReadDeck(fileId, file.Name, file.Changed, deck);
    }

    public async Task<GoogleCells?> CellsAsync(string access, string fileId, int tab, CellRange? range, CellLimit limit, CancellationToken cancellationToken)
    {
        // Google Sheets still gives the cells of a file in the bin: Drive says whether it is there.
        if (await MetadataAsync(access, fileId, cancellationToken).ConfigureAwait(false) is not { } file
            || await TabsAsync(access, fileId, cancellationToken).ConfigureAwait(false) is not { } tabs)
        {
            return null;
        }

        GoogleCells Of(IReadOnlyList<IReadOnlyList<GoogleCell>> rows, bool gone = false) => new(rows, file.Name, tabs.Select(t => t.Tab).ToList(), gone);
        if (tabs.FirstOrDefault(t => t.Tab.Id == tab) is not { } found)
        {
            return Of([], gone: true);
        }

        async Task<JsonElement?> Ask(CellLimit size, string fields) => GoogleSheetFormat.Asked(found, range, size) is { } asked
            ? await GetAsync(access, $"{Sheets}{Uri.EscapeDataString(fileId)}?ranges={Uri.EscapeDataString(asked)}&fields={Uri.EscapeDataString(fields)}", cancellationToken).ConfigureAwait(false)
            : null;
        if (await Ask(limit, GoogleSheetFormat.CellFields).ConfigureAwait(false) is not { } sheet)
        {
            return Of([]);
        }

        // Rows filtered out took the place of rows to show: the cells are asked again, as far as needed to fill the limit.
        if (GoogleSheetFormat.Hides(sheet) && await Ask(GoogleSheetFormat.Searched, GoogleSheetFormat.HiddenFields).ConfigureAwait(false) is { } lines
            && GoogleSheetFormat.Reach(lines, limit) is { } reach && (reach.Rows > limit.Rows || reach.Columns > limit.Columns)
            && await Ask(reach, GoogleSheetFormat.CellFields).ConfigureAwait(false) is { } further)
        {
            sheet = further;
        }

        return Of(GoogleSheetFormat.ReadCells(sheet, limit));
    }

    public async Task<Stream> SlideAsync(string access, string fileId, string slideId, long maxBytes, CancellationToken cancellationToken)
    {
        var address = $"{Slides}{Uri.EscapeDataString(fileId)}/pages/{Uri.EscapeDataString(slideId)}/thumbnail"
            + "?thumbnailProperties.mimeType=PNG&thumbnailProperties.thumbnailSize=LARGE";
        var image = await GetAsync(access, address, cancellationToken, patient: true).ConfigureAwait(false);
        return Text(image, "contentUrl") is { } content
            ? await download.GetAsync(content, maxBytes, null, cancellationToken).ConfigureAwait(false)
            : throw new HttpRequestException("Google gave no image for a slide.");
    }

    public async Task<byte[]?> PdfAsync(string access, string fileId, CancellationToken cancellationToken)
    {
        try
        {
            return await SendAsync(
                exports, access, $"{Drive}{Uri.EscapeDataString(fileId)}/export?mimeType=application/pdf", content => content.ReadAsByteArrayAsync(cancellationToken), patient: true,
                cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException error) when (error.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            throw new GoogleFileRefusedException("The document is too heavy.");
        }
    }

    public async Task<Stream> ContentAsync(string access, string fileId, long maxBytes, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        for (var waits = 0; ; waits++)
        {
            try
            {
                return await download.GetAsync($"{Drive}{Uri.EscapeDataString(fileId)}?alt=media&supportsAllDrives=true", maxBytes, access, cancellationToken, progress).ConfigureAwait(false);
            }
            catch (GoogleSlowException slow) when (waits < MaxWaits)
            {
                await Task.Delay(Pause(slow.After), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public async Task<Stream?> ThumbnailAsync(string access, string fileId, bool large, CancellationToken cancellationToken) =>
        await MetadataAsync(access, fileId, cancellationToken).ConfigureAwait(false) is { Thumbnail: { } thumbnail }
            ? await download.GetAsync(large ? Larger(thumbnail) : thumbnail, MaxThumbnailBytes, access, cancellationToken).ConfigureAwait(false)
            : null;

    /// <summary>Google ends the address of a thumbnail with its size, 220 px: 1600 px for a viewer; an address written another way is left as it is.</summary>
    internal static string Larger(string thumbnail) =>
        thumbnail.LastIndexOf("=s", StringComparison.Ordinal) is var at and > 0 && thumbnail.AsSpan(at + 2) is { Length: > 0 } size && !size.ContainsAnyExceptInRange('0', '9')
            ? thumbnail[..at] + "=s1600" : thumbnail;

    public void Dispose()
    {
        client.Dispose();
        exports.Dispose();
        download.Dispose();
    }

    /// <summary>The slides of a presentation as the Slides API gives them; its size is in EMU, of which only the shape is kept (1920 wide).</summary>
    internal static GoogleFound ReadDeck(string fileId, string name, DateTimeOffset? changed, JsonElement deck)
    {
        var slides = deck.TryGetProperty("slides", out var pages) && pages.ValueKind == JsonValueKind.Array
            ? pages.EnumerateArray().Where(p => Text(p, "objectId") is not null).Select(p => new GoogleSlide(
                Text(p, "objectId")!,
                p.TryGetProperty("slideProperties", out var properties) && properties.TryGetProperty("isSkipped", out var skipped) && skipped.ValueKind == JsonValueKind.True)).ToList()
            : [];
        var (width, height) = deck.TryGetProperty("pageSize", out var size) ? (Magnitude(size, "width"), Magnitude(size, "height")) : (0, 0);
        return new GoogleFound(fileId, name, changed, GoogleFileKind.Slides)
        {
            Width = 1920,
            Height = width > 0 && height > 0 ? (int)Math.Round(1920 * height / width) : 1080,
            Slides = slides,
        };
    }

    /// <summary>The tabs that hold cells, the hidden ones left out; null when the file is gone.</summary>
    private async Task<IReadOnlyList<SheetTab>?> TabsAsync(string access, string fileId, CancellationToken cancellationToken) =>
        await GetAsync(access, $"{Sheets}{Uri.EscapeDataString(fileId)}?fields={Uri.EscapeDataString(GoogleSheetFormat.TabFields)}", cancellationToken).ConfigureAwait(false) is { } sheet
            ? GoogleSheetFormat.ReadTabs(sheet)
            : null;

    private async Task<(string Name, DateTimeOffset? Changed, string? Thumbnail, GoogleFileKind Kind, string Type, JsonElement Read)?> MetadataAsync(string access, string fileId, CancellationToken cancellationToken)
    {
        var address = $"{Drive}{Uri.EscapeDataString(fileId)}?supportsAllDrives=true&fields=name,mimeType,trashed,modifiedTime,thumbnailLink,{DriveFormats.Fields}";
        if (await GetAsync(access, address, cancellationToken).ConfigureAwait(false) is not { } file
            || Text(file, "mimeType") is not { } type || KindOf(type) is not { } kind || (file.TryGetProperty("trashed", out var trashed) && trashed.ValueKind == JsonValueKind.True))
        {
            return null;
        }

        return (Text(file, "name") ?? "Google",
            DateTimeOffset.TryParse(Text(file, "modifiedTime"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at.ToUniversalTime() : DateTimeOffset.UnixEpoch,
            Text(file, "thumbnailLink"),
            kind,
            type,
            file);
    }

    private static GoogleFileKind? KindOf(string type) => Kinds.TryGetValue(type, out var kind) ? kind : DriveFormats.Takes(type) ? GoogleFileKind.Drive : null;

    private async Task<JsonElement?> GetAsync(string access, string address, CancellationToken cancellationToken, bool patient = false)
    {
        var body = await SendAsync(client, access, address, content => content.ReadAsStringAsync(cancellationToken), patient, cancellationToken).ConfigureAwait(false);
        if (body is null)
        {
            return null;
        }

        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    /// <summary>
    /// What Google answers; null for a file deleted or not shared with the account. Only a copy in the background is
    /// <paramref name="patient"/> when Google asks to slow down: a page never waits.
    /// </summary>
    private async Task<T?> SendAsync<T>(
        HttpClient sender, string access, string address, Func<HttpContent, Task<T>> read, bool patient, CancellationToken cancellationToken)
        where T : class
    {
        for (var waits = 0; ; waits++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
            using var response = await sender.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return await read(response.Content).ConfigureAwait(false);
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            switch (Judge(response.StatusCode, body))
            {
                case Refusal.Gone:
                    return null;
                case Refusal.Access:
                    throw new GoogleAccessException("Google no longer takes this access token.");
                case Refusal.NotGiven:
                    throw new GoogleFileRefusedException("Google does not give this document: too heavy, or its owner forbids it.");
                case Refusal.Slow when patient && waits < MaxWaits:
                    await Task.Delay(Pause(response.Headers.RetryAfter?.Delta), cancellationToken).ConfigureAwait(false);
                    break;
                default:
                    LogRefused(logger, request.RequestUri!.Host, (int)response.StatusCode, body.Length > 500 ? body[..500] : body);
                    throw new HttpRequestException($"Google answered with HTTP {(int)response.StatusCode}.");
            }
        }
    }

    private static TimeSpan Pause(TimeSpan? asked) => asked is { } wait && wait < LongestWait ? wait : Wait;

    internal enum Refusal
    {
        /// <summary>The file is deleted, or not chosen for Linkivi with this account.</summary>
        Gone,

        Access,

        /// <summary>Too many calls: Google takes them again a little later.</summary>
        Slow,

        /// <summary>A document over the 10 MB Google converts, or a file whose owner forbids to download it or that Google finds dangerous.</summary>
        NotGiven,

        /// <summary>Google down, or Linkivi's registration at Google incomplete (an API not turned on).</summary>
        Down,
    }

    internal static Refusal Judge(HttpStatusCode status, string body) => status switch
    {
        HttpStatusCode.NotFound => Refusal.Gone,
        HttpStatusCode.Unauthorized => Refusal.Access,
        HttpStatusCode.TooManyRequests => Refusal.Slow,
        HttpStatusCode.Forbidden when body.Contains("ateLimitExceeded", StringComparison.Ordinal) => Refusal.Slow,
        HttpStatusCode.Forbidden when body.Contains("exportSizeLimitExceeded", StringComparison.Ordinal)
            || body.Contains("cannotExportFile", StringComparison.Ordinal) || body.Contains("cannotDownload", StringComparison.Ordinal) => Refusal.NotGiven,
        HttpStatusCode.Forbidden when body.Contains("appNotAuthorizedToFile", StringComparison.Ordinal)
            || body.Contains("insufficientFilePermissions", StringComparison.Ordinal) => Refusal.Gone,
        _ => Refusal.Down,
    };

    private static double Magnitude(JsonElement size, string name) =>
        size.TryGetProperty(name, out var dimension) && dimension.TryGetProperty("magnitude", out var magnitude) && magnitude.TryGetDouble(out var value) ? value : 0;

    private static string? Text(JsonElement? element, string name) =>
        element is { ValueKind: JsonValueKind.Object } found && found.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text ? text : null;

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Host} refused a call with HTTP {Status}: {Body}")]
    private static partial void LogRefused(ILogger logger, string host, int status, string body);
}
