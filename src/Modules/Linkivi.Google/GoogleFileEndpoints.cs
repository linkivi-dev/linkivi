using Linkivi.Accounts.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;

namespace Linkivi.Google;

/// <summary>
/// What the pages ask about the Google files (ADR 0043): what Google's window needs, the thumbnail of a file chosen, a table before it is saved, the progress of a copy;
/// and, with « Google:Source » = « Fake », a window that stands for Google's.
/// </summary>
internal static class GoogleFileEndpoints
{
    /// <summary>The script of Google's window.</summary>
    private const string PickerScript = "https://apis.google.com/js/api.js";

    public static void Map(IEndpointRouteBuilder endpoints, bool fake)
    {
        endpoints.MapGet(IGoogleFiles.PickerPath, async (HttpContext http, ISignedInPerson person, GoogleFileService files, IIntegrations integrations, CancellationToken cancellationToken) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            if (person.Organization?.CanEdit != true)
            {
                return Results.NotFound();
            }

            var (_, access) = await files.PickerAccessAsync(cancellationToken).ConfigureAwait(false);
            return access is not null && await integrations.GetAsync(IIntegrations.Google, cancellationToken).ConfigureAwait(false) is { } credentials
                ? Results.Json(new { script = fake ? FakeGooglePicker.Path : PickerScript, token = access, project = Project(credentials.ClientId) })
                : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        });
        endpoints.MapGet("/google/files/{id}/thumbnail", async (string id, HttpContext http, ISignedInPerson person, GoogleFileService files, CancellationToken cancellationToken) =>
        {
            if (person.Organization is null || await files.ThumbnailAsync(id, cancellationToken).ConfigureAwait(false) is not { } image)
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "private, max-age=600";
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Stream(image, "image/png");
        });
        endpoints.MapGet(IGoogleSheets.TablePath, async (string file, int tab, string? range, HttpContext http, ISignedInPerson person, IGoogleSheets sheets, CancellationToken cancellationToken) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var cells = string.IsNullOrWhiteSpace(range) ? null : CellRange.Parse(range);
            if (person.Organization?.CanEdit != true || (cells is null && !string.IsNullOrWhiteSpace(range)))
            {
                return Results.NotFound();
            }

            return await sheets.ReadAsync(file, tab, cells?.Text, recent: true, cancellationToken).ConfigureAwait(false) is { } table
                ? Results.Json(new { problem = table.Problem.ToString(), table.ReadAt, table.Rows })
                : Results.NotFound();
        });
        endpoints.MapGet(IGoogleFiles.CopiesPath + "/{id:guid}", async (Guid id, IGoogleFiles files, CancellationToken cancellationToken) =>
            (await files.FindCopiesAsync([id], cancellationToken).ConfigureAwait(false)).GetValueOrDefault(id) is { } copy
                ? Results.Json(new { state = copy.State.ToString().ToLowerInvariant(), done = copy.Slides.Count, total = copy.SlideCount })
                : Results.NotFound());
        if (fake)
        {
            endpoints.MapGet(FakeGooglePicker.Path, (IStringLocalizer<GoogleText> t) => Results.Content(FakeGooglePicker.Script(t), "text/javascript; charset=utf-8"));
        }
    }

    /// <summary>The number of Linkivi's Google Cloud project, which begins its client id: Google's window gives Linkivi the files picked with it.</summary>
    internal static string Project(string clientId) => clientId.Split('-')[0] is { Length: > 0 } number && number.All(char.IsAsciiDigit) ? number : "";
}
