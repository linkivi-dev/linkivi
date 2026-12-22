using System.Text.Json;
using Linkivi.Google.Contracts;
using Linkivi.Modularity;

namespace Linkivi.Google;

/// <summary>The Google account of an organization (ADR 0043): at most one, for every Google application. The refresh token is kept protected.</summary>
internal sealed class GoogleAccount : IOrganizationOwned
{
    public const int IdMaxLength = 200;

    public const int EmailMaxLength = 320;

    public Guid OrganizationId { get; set; }

    /// <summary>Google's stable id of the account (« sub »).</summary>
    public string Subject { get; set; } = "";

    public string Email { get; set; } = "";

    /// <summary>Protected by ASP.NET Data Protection (<see cref="GoogleSession.Purpose"/>).</summary>
    public string RefreshToken { get; set; } = "";

    public DateTimeOffset ConnectedAt { get; set; }

    /// <summary>The member who connected it.</summary>
    public Guid ConnectedBy { get; set; }

    /// <summary>When Google refused the refresh token (access withdrawn or expired): the account is to reconnect.</summary>
    public DateTimeOffset? LostAt { get; set; }
}

/// <summary>« Mise à jour automatique » of a company, on when there is no row (applications.md, rule 124).</summary>
internal sealed class GooglePreference : IOrganizationOwned
{
    public Guid OrganizationId { get; set; }

    public bool AutoUpdate { get; set; } = true;
}

/// <summary>
/// A file chosen in Google's window (applications.md, rules 122 and 128), with what Google said of it the last time it was asked, at most
/// every 10 minutes: its name, its slides or its tabs, when it was last changed, or that it is gone.
/// </summary>
internal sealed class ChosenFile : IOrganizationOwned
{
    public const int NameMaxLength = 200;

    public Guid OrganizationId { get; set; }

    public string FileId { get; set; } = "";

    public string Name { get; set; } = "";

    public GoogleFileKind Kind { get; set; }

    /// <summary>What a file of Google Drive is; null for the other kinds.</summary>
    public DriveForm? Form { get; set; }

    /// <summary>The ids of the tabs of a spreadsheet, in order, beside <see cref="TabNames"/>.</summary>
    public List<int> TabIds { get; set; } = [];

    public List<string> TabNames { get; set; } = [];

    public int Slides { get; set; }

    public int Skipped { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>Deleted, or no longer shared with the account: out of the list of the files chosen until it is chosen again.</summary>
    public bool Gone { get; set; }

    /// <summary>« Retirer de Linkivi » (medias.md, rule 25): no longer offered until it is chosen again; the contents that show it keep following it.</summary>
    public bool Removed { get; set; }

    public DateTimeOffset ChosenAt { get; set; }

    public DateTimeOffset CheckedAt { get; set; }

    public GoogleFile View() => new(FileId, Name, Slides, Skipped, Width, Height, UpdatedAt)
    {
        Kind = Kind,
        Form = Form,
        Tabs = TabIds.Zip(TabNames, (id, name) => new GoogleTab(id, name)).ToList(),
    };

    public void Take(GoogleFound read)
    {
        Name = read.Name.Length > NameMaxLength ? read.Name[..NameMaxLength] : read.Name;
        (Kind, Form) = (read.Kind, read.Form);
        Take(read.Tabs);
        (Slides, Skipped) = (read.Slides.Count, read.Slides.Count(s => s.Skipped));
        (Width, Height, UpdatedAt, Gone) = (read.Width, read.Height, read.UpdatedAt, false);
    }

    /// <summary>The tabs as they are now; nothing changes when they are the same.</summary>
    public void Take(IReadOnlyList<GoogleTab> tabs)
    {
        if (!tabs.Select(t => (t.Id, t.Name)).SequenceEqual(TabIds.Zip(TabNames)))
        {
            (TabIds, TabNames) = (tabs.Select(t => t.Id).ToList(), tabs.Select(t => t.Name).ToList());
        }
    }
}

/// <summary>
/// The copy of a presentation, of a document or of a file of Google Drive asked for by a member (ADR 0043): done in the background by <see cref="GoogleCopyWorker"/>, as that member. Its
/// slides are media kept with the content, out of the library.
/// </summary>
internal sealed class GoogleCopy : IOrganizationOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public string FileId { get; set; } = "";

    public GoogleFileKind Kind { get; set; }

    /// <summary>« Copier dans la médiathèque » (medias.md, rule 25): ordinary media of the library, rather than those of a content.</summary>
    public bool ToLibrary { get; set; }

    /// <summary>The person closed it in the panel that follows the copies into the library (medias.md, rule 26).</summary>
    public bool Closed { get; set; }

    public GoogleCopyState State { get; set; }

    public GoogleCopyProblem Problem { get; set; }

    /// <summary>The slides announced when it was asked for, then those of the copy; the pages of a document are counted once Google gave them.</summary>
    public int SlideCount { get; set; }

    /// <summary>The media of the slides already kept, in order.</summary>
    public List<Guid> Slides { get; set; } = [];

    /// <summary>Google's stable ids of the slides, in the same order: they find a slide again once the presentation is reordered.</summary>
    public List<string> SlideIds { get; set; } = [];

    /// <summary>The numbers, from 1, of the slides Google Slides skips.</summary>
    public List<int> Skipped { get; set; } = [];

    /// <summary>The <see cref="PageShape"/> of each page of a document, JSON.</summary>
    public string Shapes { get; set; } = "[]";

    /// <summary>The length of a video of Google Drive, to the second above.</summary>
    public int Seconds { get; set; }

    public DateTimeOffset RequestedAt { get; set; }

    /// <summary>The member who asked for it: the copy is made with their rights.</summary>
    public Guid RequestedBy { get; set; }

    public DateTimeOffset? CopiedAt { get; set; }

    /// <summary>When the file copied was last changed in Google, as Google gave it before the first slide.</summary>
    public DateTimeOffset? FileUpdatedAt { get; set; }

    public GoogleCopyView View() => new(Id, FileId, State, SlideCount, Slides, Skipped, CopiedAt, Problem, FileUpdatedAt)
    {
        SlideIds = SlideIds,
        Shapes = JsonSerializer.Deserialize<List<PageShape>>(Shapes) ?? [],
        Seconds = Seconds,
        RequestedAt = RequestedAt,
    };
}

/// <summary>
/// The cells of a tab or of a range of a spreadsheet, as they were last read (applications.md, rule 128; ADR 0044): kept so that the screens
/// still show them when Google does not answer, the account is to reconnect or the file is gone.
/// </summary>
internal sealed class ReadTable : IOrganizationOwned
{
    public const int KeyLength = 32;

    public const int RangeMaxLength = 20;

    public Guid OrganizationId { get; set; }

    /// <summary><see cref="IGoogleSheets.KeyOf"/> of the file, the tab and the range.</summary>
    public string Key { get; set; } = "";

    public string FileId { get; set; } = "";

    /// <summary>The rows, JSON; empty while Google never gave any.</summary>
    public string Cells { get; set; } = "[]";

    public DateTimeOffset? ReadAt { get; set; }

    public DateTimeOffset AttemptedAt { get; set; }

    /// <summary>Why the last try gave nothing new.</summary>
    public SheetProblem Problem { get; set; }
}
