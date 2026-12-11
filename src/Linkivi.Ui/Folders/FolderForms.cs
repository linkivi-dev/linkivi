using System.Globalization;

namespace Linkivi.Ui;

/// <summary>
/// Items dropped on a target (interface.md, rules 20 to 23): « Items » holds their ids separated by commas; « Target » is a folder or an item id,
/// « out » to take them out of their folder, « new » for a new folder with them. Sent by the hidden form of the page, the selection bar
/// and « Déplacer vers… ».
/// </summary>
public sealed class FolderDrop
{
    public string? Items { get; set; }

    public string? Target { get; set; }

    public IReadOnlyList<Guid> ItemIds => [.. (Items ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(t => Guid.TryParse(t, CultureInfo.InvariantCulture, out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty).Distinct()];

    public bool New => Target == "new";

    public bool Out => Target == "out";

    public Guid? TargetId => Guid.TryParse(Target, CultureInfo.InvariantCulture, out var id) ? id : null;
}

/// <summary>The name typed on a folder's card.</summary>
public sealed class FolderRename
{
    public Guid Id { get; set; }

    public string? Name { get; set; }
}

/// <summary>« Annuler » in a message: « undo » removes a folder just made, « restore » brings back a deleted one.</summary>
public sealed class FolderUndo
{
    public Guid Id { get; set; }

    public string? Action { get; set; }
}

public enum FolderDoneKind
{
    Created,
    Moved,
    Out,
    Deleted,
    Restored,
    Renamed,
    Undone,
}

/// <summary>What the page says after a folder action, read from the address (« done=folder-created&amp;f=…&amp;fn=2 »).</summary>
public sealed record FolderDone(FolderDoneKind Kind, Guid? Folder, int Count)
{
    public const string Prefix = "folder-";

    public static FolderDone? Read(string? done, Guid? folder, int count) =>
        done is { } text && text.StartsWith(Prefix, StringComparison.Ordinal)
        && Enum.TryParse<FolderDoneKind>(text[Prefix.Length..], ignoreCase: true, out var kind) && Enum.IsDefined(kind)
            ? new FolderDone(kind, folder, Math.Max(0, count))
            : null;

    /// <summary>The query that asks the page for this message.</summary>
    public string Query => "done=" + Prefix + Kind.ToString().ToLowerInvariant() + (Folder is { } f ? $"&f={f}" : "") + (Count > 0 ? $"&fn={Count.ToString(CultureInfo.InvariantCulture)}" : "");
}

/// <summary>A folder offered by « Ranger dans… » and « Déplacer vers… ».</summary>
public sealed record FolderChoice(Guid Id, string Name);
