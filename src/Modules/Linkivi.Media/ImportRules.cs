using Linkivi.Media.Contracts;
using Linkivi.Media.Pages;
using Linkivi.Organizations.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Media;

/// <summary>The one place that compares a file with the limits of the offer (medias.md, rules 10 to 10 ter; ADR 0042).</summary>
internal sealed class ImportRules(IOfferLimits offers, IMediaSpace space, IStringLocalizer<MediaText> text) : IImportRules
{
    /// <summary>A video cut at « 5:00 » often lasts a few frames more.</summary>
    private const double SecondsTolerance = 1;

    public async Task<ImportRefusal?> RefusedAsync(bool video, long size, double seconds, CancellationToken cancellationToken = default)
    {
        if (await offers.CurrentAsync(cancellationToken).ConfigureAwait(false) is not { } limits)
        {
            return null;
        }

        if (video && size > limits.VideoBytes)
        {
            return ImportRefusal.TooHeavyForOffer;
        }

        if (video && seconds > limits.VideoSeconds + SecondsTolerance)
        {
            return ImportRefusal.TooLongForOffer;
        }

        return limits.StorageBytes is { } storage && await space.UsedAsync(cancellationToken).ConfigureAwait(false) + Math.Max(1, size) > storage
            ? ImportRefusal.StorageFull
            : null;
    }

    public async Task<long> MaxBytesAsync(bool video, CancellationToken cancellationToken = default) =>
        video
            ? Math.Min(ImportLimits.MaxVideoBytes, (await offers.CurrentAsync(cancellationToken).ConfigureAwait(false))?.VideoBytes ?? long.MaxValue)
            : ImportLimits.MaxBytes;

    public async Task<ImportNote?> ExplainAsync(IReadOnlyList<ImportedFile> files, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (await offers.CurrentAsync(cancellationToken).ConfigureAwait(false) is not { } limits
            || files.FirstOrDefault(f => Applies(f, limits)) is not { Refusal: { } refusal } file)
        {
            return null;
        }

        var why = OfferWording.Why(refusal, limits, text);
        var name = MediaService.NameOf(file.FileName);
        var said = refusal switch
        {
            ImportRefusal.StorageFull => await FullAsync(limits, cancellationToken).ConfigureAwait(false),
            ImportRefusal.TooHeavyForOffer when file.Size > 0 => text["NoteHeavy", name, Sizes.Format(file.Size, text), why],
            ImportRefusal.TooLongForOffer when file.Seconds > 0 => text["NoteLong", name, Sizes.Clock(file.Seconds), why],
            _ => text["NoteOther", name, why],
        };
        var buyer = await offers.BuyerAsync(cancellationToken).ConfigureAwait(false);
        var fits = refusal == ImportRefusal.StorageFull ? null : OfferWording.Fits(await offers.OffersAsync(cancellationToken).ConfigureAwait(false), limits, file);
        if (refusal != ImportRefusal.StorageFull && fits is null)
        {
            return new ImportNote(said + " " + text["LimitHelp"]);
        }

        var link = refusal == ImportRefusal.StorageFull ? buyer.StorageUrl : buyer.UpgradeUrl;
        return buyer.IsOwner
            ? new ImportNote(said, link is null ? null : OfferWording.Action(refusal, limits.Plan, text), link)
            : new ImportNote(buyer.OwnerName is { } owner ? said + " " + text["AskOwner", owner] : said);
    }

    /// <summary>« Votre bibliothèque est pleine… », or the room left when the file is only too big for it.</summary>
    public async Task<string> FullAsync(OfferLimits limits, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(limits);
        var room = (limits.StorageBytes ?? 0) - await space.UsedAsync(cancellationToken).ConfigureAwait(false);
        return room > 0 ? text["NoRoom", Sizes.Format(room, text)] : text["NoteFull"];
    }

    /// <summary>A refusal kept from an earlier copy says nothing once the offer accepts the file.</summary>
    private static bool Applies(ImportedFile file, OfferLimits limits) => file.Refusal switch
    {
        ImportRefusal.TooHeavyForOffer => file.Size == 0 || file.Size > limits.VideoBytes,
        ImportRefusal.TooLongForOffer => file.Seconds == 0 || file.Seconds > limits.VideoSeconds,
        ImportRefusal.StorageFull => true,
        _ => false,
    };
}
