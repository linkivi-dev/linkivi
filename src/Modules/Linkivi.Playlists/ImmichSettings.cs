namespace Linkivi.Playlists;

/// <summary>
/// The settings of a content « Album Immich », kept as JSON in the content (applications.md, rules 108 to 117; ADR 0039): the album, the copy
/// whose items it shows, and how they are shown. The items are written once the copy is done; until then the content waits, out of the
/// screens.
/// </summary>
public sealed record ImmichSettings
{
    public const string Recent = "recent";

    public const string Oldest = "oldest";

    /// <summary>« Les plus récents » at first (rule 109).</summary>
    public const int DefaultCount = 50;

    /// <summary>The copy of the Immich module whose items the content shows (<see cref="Immich.Contracts.IImmichCopies"/>).</summary>
    public Guid CopyId { get; init; }

    public string AlbumId { get; init; } = "";

    /// <summary>The name of the album in Immich at the last copy.</summary>
    public string AlbumName { get; init; } = "";

    /// <summary>When the album copied was last changed in Immich: a later change is copied again (rule 117).</summary>
    public DateTimeOffset? AlbumChangedAt { get; init; }

    /// <summary>« Album introuvable dans Immich » (rule 114): the items already copied still pass.</summary>
    public bool AlbumGone { get; init; }

    /// <summary>« Tout l'album » (the <see cref="Immich.Contracts.IImmichCopies.MaxItems"/> most recent); otherwise « Les plus récents » (<see cref="Count"/>).</summary>
    public bool All { get; init; }

    public int Count { get; init; } = DefaultCount;

    public int Asked => All ? Immich.Contracts.IImmichCopies.MaxItems : Count;

    /// <summary>The items copied, the most recent first.</summary>
    public IReadOnlyList<ImmichShownItem> Items { get; init; } = [];

    /// <summary>The items unticked in the strip (rule 109): they stay unticked after the updates.</summary>
    public IReadOnlyList<string> Unchecked { get; init; } = [];

    public DateTimeOffset? CopiedAt { get; init; }

    /// <summary>The copy of « Mettre à jour depuis Immich » while it runs, or once it failed; the items shown stay those of <see cref="CopyId"/>.</summary>
    public Guid? UpdateId { get; init; }

    /// <summary>The copy « Mise à jour automatique » started: once it is <see cref="CopyId"/>, the row says « Mis à jour automatiquement le … ».</summary>
    public Guid? AutoCopyId { get; init; }

    public bool AutoUpdated => AutoCopyId is { } auto && auto == CopyId && CopiedAt is not null;

    /// <summary><see cref="Recent"/> (the default), <see cref="Oldest"/> or <see cref="SlideshowSettings.Random"/> (rule 110).</summary>
    public string Order { get; init; } = Recent;

    /// <summary>How long each photo stays; the videos play whole, once (rule 110).</summary>
    public int SecondsPerPhoto { get; init; } = 10;

    /// <summary>The videos: 0 without sound (the default), otherwise 1 to 100 %.</summary>
    public int Volume { get; init; }

    public string Transition { get; init; } = SlideshowSettings.Fade;

    /// <summary><see cref="SlideshowSettings.Slow"/>, <see cref="SlideshowSettings.NormalSpeed"/> (the default) or <see cref="SlideshowSettings.Fast"/> (rule 39 bis).</summary>
    public string TransitionSpeed { get; init; } = SlideshowSettings.NormalSpeed;

    /// <summary><see cref="ContentSettings.Whole"/> (the default) or <see cref="ContentSettings.Fill"/>.</summary>
    public string Fit { get; init; } = ContentSettings.Whole;

    /// <summary>Around an item shown whole: blurred (the default), black or a colour.</summary>
    public string? Background { get; init; }

    public string? BackgroundColor { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    /// <summary>The name in the playlist; null for the album's name.</summary>
    public string? Name { get; init; }

    public string NameShown => Name ?? AlbumName;

    public string BackgroundShown => Background ?? ContentSettings.Blur;

    /// <summary>The items that pass, in the order chosen (the random order is drawn by the player).</summary>
    public IReadOnlyList<ImmichShownItem> Played
    {
        get
        {
            var ticked = Items.Where(i => !Unchecked.Contains(i.ItemId));
            return (Order == Oldest ? ticked.Reverse() : ticked).ToList();
        }
    }

    public int Photos => Played.Count(i => !i.Video);

    public int Videos => Played.Count(i => i.Video);

    /// <summary>How long the content lasts: each photo for its duration, each video whole.</summary>
    public int TotalSeconds => Math.Max(Applications.MinSeconds, Played.Sum(i => i.Video ? Math.Max(Applications.MinSeconds, i.Seconds) : SecondsPerPhoto));
}

/// <summary>An item copied from Immich: the media kept with the content, and the length of a video in seconds.</summary>
public sealed record ImmichShownItem(string ItemId, Guid MediaId, bool Video, int Seconds, DateTime TakenAt);
