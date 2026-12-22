using Linkivi.Media.Contracts;
using Linkivi.Media.Pages;
using Microsoft.Extensions.Localization;

namespace Linkivi.Media;

/// <summary>
/// The copies into the library of every module, with the conversion of their videos and the words of the pages (medias.md, rule 26).
/// </summary>
internal sealed class LibraryCopies(
    IEnumerable<ILibraryCopySource> sources, IMediaLibrary library, IImportRules rules, MediaAccess access, IStringLocalizer<MediaText> text, TimeProvider clock) : ILibraryCopies
{
    /// <summary>An ended copy nobody closed leaves the panel by itself after a week.</summary>
    private static readonly TimeSpan Followed = TimeSpan.FromDays(7);

    public async Task<IReadOnlyDictionary<string, LibraryCopyView>> LastAsync(
        LibraryCopyOrigin origin, IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken = default)
    {
        if (!access.CanView || itemIds.Count == 0 || sources.FirstOrDefault(s => s.Origin == origin) is not { } source)
        {
            return new Dictionary<string, LibraryCopyView>();
        }

        var views = await ViewAsync(await source.LastAsync(itemIds, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
        return views.ToDictionary(v => v.ItemId);
    }

    public async Task<IReadOnlyList<LibraryCopyView>> FollowedAsync(CancellationToken cancellationToken = default)
    {
        if (!access.CanView)
        {
            return [];
        }

        var copies = new List<LibraryCopy>();
        foreach (var source in sources)
        {
            copies.AddRange(await source.FollowedAsync(access.AccountId, clock.GetUtcNow() - Followed, cancellationToken).ConfigureAwait(false));
        }

        return await ViewAsync(copies.OrderBy(c => c.RequestedAt).ToList(), cancellationToken).ConfigureAwait(false);
    }

    public async Task CancelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        foreach (var source in sources)
        {
            if (await source.CancelAsync(id, access.AccountId, cancellationToken).ConfigureAwait(false))
            {
                return;
            }
        }
    }

    public async Task CloseAsync(Guid? id, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        foreach (var source in sources)
        {
            await source.CloseAsync(id, access.AccountId, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<List<LibraryCopyView>> ViewAsync(IReadOnlyList<LibraryCopy> copies, CancellationToken cancellationToken)
    {
        if (copies.Count == 0)
        {
            return [];
        }

        var media = await library.FindAsync(copies.SelectMany(c => c.Media), cancellationToken).ConfigureAwait(false);
        var views = new List<LibraryCopyView>();
        foreach (var copy in copies)
        {
            var there = copy.Media.Where(media.ContainsKey).ToList();
            var converted = Converted(copy, there.Select(id => media[id]).ToList());
            if (converted.Step == LibraryCopyStep.Done && there.Count == 0)
            {
                // Its media were deleted since: the item is as if never copied.
                continue;
            }

            // A video whose conversion failed is of no use: nothing to see, nothing to go on from.
            views.Add(await ViewAsync(converted, converted is { Video: true, Step: LibraryCopyStep.Failed } ? [] : there, cancellationToken).ConfigureAwait(false));
        }

        return views;
    }

    /// <summary>A video in the library is not ready before its conversion is over, whatever its module says.</summary>
    private static LibraryCopy Converted(LibraryCopy copy, List<MediaSummary> there)
    {
        if (!copy.Video || copy.Step == LibraryCopyStep.Failed || there.Count == 0)
        {
            return copy;
        }

        return there.Any(m => m.Failed) ? copy with { Step = LibraryCopyStep.Failed, Problem = LibraryCopyProblem.Refused }
            : there.All(m => m.Ready) ? copy with { Step = LibraryCopyStep.Done }
            : copy with { Step = LibraryCopyStep.Converting, Percent = there.Min(m => m.Progress) };
    }

    private async Task<LibraryCopyView> ViewAsync(LibraryCopy copy, List<Guid> there, CancellationToken cancellationToken)
    {
        var several = copy.Pages > 1;
        var view = new LibraryCopyView(copy.Id, copy.Origin, copy.ItemId, copy.Name, copy.Step, Label(copy, there.Count))
        {
            Mine = copy.RequestedBy == access.AccountId,
            Percent = copy.Step switch
            {
                LibraryCopyStep.Copying when several => Math.Min(copy.Media.Count, copy.Pages) * 100 / copy.Pages,
                LibraryCopyStep.Copying or LibraryCopyStep.Converting => copy.Percent,
                _ => null,
            },
            Media = there,
            Several = several,
        };
        if (copy.Step != LibraryCopyStep.Failed)
        {
            return view;
        }

        var refusal = copy.Problem switch
        {
            LibraryCopyProblem.TooHeavy => ImportRefusal.TooHeavyForOffer,
            LibraryCopyProblem.TooLong => ImportRefusal.TooLongForOffer,
            LibraryCopyProblem.StorageFull => ImportRefusal.StorageFull,
            _ => (ImportRefusal?)null,
        };
        var note = refusal is null ? null : await rules.ExplainAsync([new ImportedFile(copy.Name, refusal, null, copy.Size, copy.Seconds)], cancellationToken).ConfigureAwait(false);
        var kept = there.Count switch { 0 => text["CopyNothing"], 1 => text["CopyKeptOne"], var n => text["CopyKeptMany", n] };
        return view with { Why = $"{note?.Text ?? text["CopyProblem" + (refusal is null ? copy.Problem : LibraryCopyProblem.Refused), copy.Origin].Value} {kept}", LinkText = note?.LinkText, Link = note?.Link };
    }

    private string Label(LibraryCopy copy, int there) => copy.Step switch
    {
        LibraryCopyStep.Preparing => copy.Origin == LibraryCopyOrigin.Canva ? text[copy.Video ? "CopyPreparingVideo" : "CopyPreparingPages", copy.Origin] : text["CopyPreparing"],
        LibraryCopyStep.Copying when copy.Pages > 1 => text["CopyPage", Math.Min(copy.Media.Count + 1, copy.Pages), copy.Pages],
        LibraryCopyStep.Copying => text["CopyRunning"],
        LibraryCopyStep.Converting => text["CopyConverting"],
        LibraryCopyStep.Done => copy.Pages > 1 ? text[there == 1 ? "CopyDoneOne" : "CopyDoneMany", there] : text["CopyDone"],
        _ => text[there > 0 ? "CopyCut" : "CopyImpossible"],
    };
}
