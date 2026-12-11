using System.Text.Json.Nodes;
using Linkivi.Folders.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;
using Linkivi.Playlists.Pages;

namespace Linkivi.Playlists.Compositions;

/// <summary>A save of the composer: the version it was opened on, the name, the page and, for a new one opened from a list, that list and where it goes (from 0).</summary>
public sealed record CompositionSave(uint Version, string? Name, JsonNode? Doc, Guid? PlaylistId, int? At)
{
    /// <summary>The scene and part (from 0) it was made for, or the composition it replaces in its list (compositions.md, rules 2 ter and 2 quater).</summary>
    public Guid? SceneId { get; init; }

    public int? Part { get; init; }

    public Guid? Replaces { get; init; }

    public bool Fixed { get; init; }

    /// <summary>The folder of the Compositions page it was made in: it goes in it (interface.md, rule 21).</summary>
    public Guid? Folder { get; init; }
}

/// <summary>« Enregistrer comme modèle… »: the name and the page.</summary>
public sealed record TemplateSave(string? Name, JsonNode? Doc);

/// <summary>
/// The calls of the composer (compositions.md, rules 18 to 21; ADR 0022), with the antiforgery token in the header. A save is a PUT:
/// the limit on form posts does not count the automatic saves.
/// </summary>
internal static class CompositionEndpoints
{
    public const string New = "new";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        CompositionFeeds.Map(endpoints);
        endpoints.MapPut("/compositions/{target}", async (
            string target, CompositionSave save, CompositionLibrary compositions, CompositionPlacement placement, IFolders folders, PlaylistAccess access, IAntiforgery antiforgery,
            IStringLocalizer<ComposerText> t, HttpContext http, CancellationToken cancellationToken) =>
        {
            if (await RefusedAsync(access, antiforgery, http).ConfigureAwait(false) is { } refused)
            {
                return refused;
            }

            Guid? id = target == New ? null : Guid.TryParse(target, out var known) ? known : Guid.Empty;
            if (id == Guid.Empty)
            {
                return Results.NotFound();
            }

            var joins = save.Replaces is null ? save.PlaylistId : null;
            var saved = await compositions.SaveAsync(id, save.Version, save.Name, save.Doc, joins, save.At, cancellationToken).ConfigureAwait(false);
            if (id is null && saved is { Outcome: PlaylistOutcome.Done, Id: { } created })
            {
                await placement.PlaceAsync(created, save.PlaylistId, new(save.SceneId, save.Part, save.Replaces) { Fixed = save.Fixed }, (scene, part) => t["PartList", scene, part], cancellationToken).ConfigureAwait(false);
                if (save.Folder is { } folder)
                {
                    await folders.MoveAsync(FolderKind.Composition, [created], folder, cancellationToken).ConfigureAwait(false);
                }
            }

            return saved.Outcome switch
            {
                PlaylistOutcome.Done => Results.Json(new { id = saved.Id, version = saved.Version }),
                PlaylistOutcome.Changed => Results.Conflict(new { reason = "changed" }),
                PlaylistOutcome.NotFound => Results.NotFound(new { reason = "gone" }),
                PlaylistOutcome.NameMissing => Results.BadRequest(new { reason = "name" }),
                PlaylistOutcome.PlanLimit => Results.Json(new { reason = "plan" }, statusCode: StatusCodes.Status403Forbidden),
                _ => Results.BadRequest(new { reason = "page" }),
            };
        }).ExcludeFromDescription();

        endpoints.MapPut("/compositions/templates", async (
            TemplateSave save, CompositionService compositions, PlaylistAccess access, IAntiforgery antiforgery, HttpContext http,
            CancellationToken cancellationToken) =>
        {
            if (await RefusedAsync(access, antiforgery, http).ConfigureAwait(false) is { } refused)
            {
                return refused;
            }

            var (outcome, template) = await compositions.SaveTemplateAsync(save.Name, save.Doc, cancellationToken).ConfigureAwait(false);
            return outcome == PlaylistOutcome.Done
                ? Results.Json(new { id = template!.Id, name = template.Name, doc = template.Doc })
                : Results.BadRequest(new { reason = outcome == PlaylistOutcome.NameMissing ? "name" : "page" });
        }).ExcludeFromDescription();

        endpoints.MapPost("/compositions/media", async (
            [FromForm] IFormFileCollection files, IMediaLibrary library, PlaylistAccess access, CancellationToken cancellationToken) =>
        {
            if (!access.CanEdit)
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            var sent = files.Where(f => f.Length > 0).ToList();
            if (sent.Count is 0 or > ImportLimits.MaxFiles)
            {
                return Results.BadRequest(new { reason = sent.Count == 0 ? "none" : "many" });
            }

            var results = await library.ImportAsync(sent.Select(f => new UploadedFile(f.FileName, f.Length, f.OpenReadStream)).ToList(), cancellationToken)
                .ConfigureAwait(false);
            var found = await library.FindAsync(results.Select(r => r.Id).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
            return Results.Json(new
            {
                media = found.Values.Where(m => m.Ready).Select(Media),
                refused = results.Where(r => r.Refusal is not null).Select(r => r.FileName),
                converting = found.Values.Where(m => !m.Ready).Select(m => m.Name),
            });
        })
            .WithMetadata(new RequestSizeLimitAttribute(ImportLimits.MaxRequestBytes))
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = ImportLimits.MaxRequestBytes })
            .ExcludeFromDescription();
    }

    /// <summary>A media of the library as the composer lists it.</summary>
    public static object Media(MediaSummary media) => new
    {
        id = media.Id,
        name = media.Name,
        w = media.Width,
        h = media.Height,
        video = media.Type == MediaType.Video,
        duration = media.Duration,
    };

    private static async Task<IResult?> RefusedAsync(PlaylistAccess access, IAntiforgery antiforgery, HttpContext http)
    {
        if (!access.CanEdit)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        return await antiforgery.IsRequestValidAsync(http).ConfigureAwait(false) ? null : Results.BadRequest(new { reason = "token" });
    }
}
