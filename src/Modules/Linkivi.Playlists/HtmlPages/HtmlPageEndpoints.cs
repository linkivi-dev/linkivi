using System.Globalization;
using Linkivi.Media.Contracts;
using Linkivi.Playlists.Pages;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.HtmlPages;

/// <summary>A save of the editor: the version it was opened on, the page and, for a new one made from a list, that list and where it goes (from 0).</summary>
public sealed record HtmlPageSave(uint Version, string? Name, string? Html, string? Css, string? Js, IReadOnlyDictionary<string, HtmlFile>? Files, string? Still, Guid? PlaylistId, int? At);

/// <summary>
/// The calls of the page editor and of the previews (applications.md, rules 139 to 150; ADR 0053). The code of a customer only ever leaves as
/// JSON or as a file to save: this site never serves it as a page of its own.
/// </summary>
internal static class HtmlPageEndpoints
{
    public const string Path = "/media/pages";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Path + "/{id:guid}/content", async (Guid id, bool? thumb, HtmlPageLibrary pages, PlaylistAccess access, HttpContext http, CancellationToken cancellationToken) =>
        {
            if (!access.CanView)
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            // The address of a thumbnail names the save it shows: it never changes.
            http.Response.Headers.CacheControl = thumb == true ? "private, max-age=604800" : "private, no-cache";
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return await pages.ReadAsync(id, cancellationToken).ConfigureAwait(false) is { } page
                ? Results.Json(thumb == true ? page.Package.ForThumbnail() : page.Package, HtmlPackage.Json)
                : Results.NotFound();
        }).ExcludeFromDescription();

        endpoints.MapGet(Path + "/{id:guid}/download", async (Guid id, HtmlPageLibrary pages, PlaylistAccess access, HttpContext http, CancellationToken cancellationToken) =>
        {
            if (!access.CanView)
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            http.Response.Headers.CacheControl = "private, no-store";
            return await pages.ReadAsync(id, cancellationToken).ConfigureAwait(false) is { } page
                ? Results.File(HtmlImport.Zip(page.Package), "application/zip", FileName(page.Card.Name))
                : Results.NotFound();
        }).ExcludeFromDescription();

        // A PUT: the limit on form posts does not count these saves.
        endpoints.MapPut(Path + "/{target}", async (
            string target, HtmlPageSave save, HtmlPageLibrary pages, HtmlPageContents contents, IImportRules rules, PlaylistAccess access, IAntiforgery antiforgery,
            IStringLocalizer<HtmlPageText> t, HttpContext http, CancellationToken cancellationToken) =>
        {
            if (await RefusedAsync(access, antiforgery, http).ConfigureAwait(false) is { } refused)
            {
                return refused;
            }

            Guid? id = target == "new" ? null : Guid.TryParse(target, out var known) ? known : Guid.Empty;
            var package = save is { Html: { } html, Css: { } css, Js: { } js } ? new HtmlPackage(html, css, js, save.Files ?? new Dictionary<string, HtmlFile>()) { Still = save.Still } : null;
            var saved = await pages.SaveAsync(id, save.Version, save.Name, package, cancellationToken).ConfigureAwait(false);
            if (id is null && saved.Id is { } created && save.PlaylistId is { } list)
            {
                await contents.JoinAsync(list, created, save.At, cancellationToken).ConfigureAwait(false);
            }

            return saved.Outcome switch
            {
                HtmlPageOutcome.Done => Results.Json(new { id = saved.Id, version = saved.Version }),
                HtmlPageOutcome.Changed => Results.Conflict(new { text = t["SaveChanged"].Value }),
                HtmlPageOutcome.NotFound => Results.NotFound(new { text = t["SaveGone"].Value }),
                HtmlPageOutcome.NameMissing => Results.BadRequest(new { reason = "name", text = t["SaveNameMissing"].Value }),
                HtmlPageOutcome.TooHeavy => Results.BadRequest(new { text = TooHeavy(saved.Size, t) }),
                HtmlPageOutcome.StorageFull => Results.BadRequest(new { text = await FullAsync(rules, save.Name, saved.Size, t, cancellationToken).ConfigureAwait(false) }),
                _ => Results.BadRequest(new { text = t["SaveUnreadable"].Value }),
            };
        })
            .WithMetadata(new RequestSizeLimitAttribute(HtmlPackage.MaxRequestBytes))
            .ExcludeFromDescription();

        endpoints.MapPost(Path + "/import", async (
            IFormFile file, ApplicationSettings applications, IImportRules rules, PlaylistAccess access, IStringLocalizer<HtmlPageText> t, CancellationToken cancellationToken) =>
        {
            if (!access.CanEdit || !await applications.IsOnAsync(Applications.HtmlPage, cancellationToken).ConfigureAwait(false))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (file.Length > HtmlPackage.MaxBytes)
            {
                return Results.BadRequest(new { text = TooHeavy(file.Length, t) });
            }

            var stream = file.OpenReadStream();
            await using (stream.ConfigureAwait(false))
            {
                var read = await HtmlImport.ReadAsync(file.FileName, stream, cancellationToken).ConfigureAwait(false);
                if (read.Package is null)
                {
                    return Results.BadRequest(new
                    {
                        text = read.Refusal switch
                        {
                            HtmlImportRefusal.NoIndex => t["ImportNoIndex"].Value,
                            HtmlImportRefusal.FileRefused => t["ImportFileRefused", read.File ?? ""].Value,
                            HtmlImportRefusal.TooHeavy => TooHeavy(read.Size, t),
                            _ => t["ImportUnreadable"].Value,
                        },
                    });
                }

                return await rules.RefusedAsync(video: false, read.Size, 0, cancellationToken).ConfigureAwait(false) is null
                    ? Results.Json(new { name = NameOf(file.FileName), size = read.Size, package = read.Package }, HtmlPackage.Json)
                    : Results.BadRequest(new { text = await FullAsync(rules, file.FileName, read.Size, t, cancellationToken).ConfigureAwait(false) });
            }
        })
            .WithMetadata(new RequestSizeLimitAttribute(ImportRequestBytes))
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = ImportRequestBytes })
            .ExcludeFromDescription();
    }

    /// <summary>Received even over the limit, to say how heavy the file is rather than cutting the connection.</summary>
    private const long ImportRequestBytes = 200 * 1024 * 1024;

    private static string TooHeavy(long bytes, IStringLocalizer<HtmlPageText> t) =>
        bytes > HtmlPackage.MaxBytes ? t["ImportTooHeavy", Megabytes(bytes)].Value : t["ImportTooMuch"].Value;

    private static string Megabytes(long bytes) => Math.Ceiling(bytes / (1024d * 1024)).ToString("0", CultureInfo.CurrentCulture);

    private static async Task<string> FullAsync(IImportRules rules, string? name, long size, IStringLocalizer<HtmlPageText> t, CancellationToken cancellationToken) =>
        (await rules.ExplainAsync([new ImportedFile(name ?? "", ImportRefusal.StorageFull, Size: size)], cancellationToken).ConfigureAwait(false))?.Text ?? t["SaveFull"].Value;

    /// <summary>« portes-ouvertes.zip » is offered as « portes-ouvertes ».</summary>
    private static string NameOf(string fileName)
    {
        var name = System.IO.Path.GetFileNameWithoutExtension(fileName).Trim();
        return name.Length > HtmlPage.NameMaxLength ? name[..HtmlPage.NameMaxLength] : name;
    }

    private static string FileName(string name) =>
        string.Concat(name.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) || c is '/' or '\\' or ':' ? '-' : c)) + ".zip";

    private static async Task<IResult?> RefusedAsync(PlaylistAccess access, IAntiforgery antiforgery, HttpContext http)
    {
        if (!access.CanEdit)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        return await antiforgery.IsRequestValidAsync(http).ConfigureAwait(false) ? null : Results.BadRequest(new { reason = "token" });
    }
}
