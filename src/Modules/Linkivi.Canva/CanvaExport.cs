using Linkivi.Canva.Contracts;
using Linkivi.Modularity;

namespace Linkivi.Canva;

/// <summary>
/// The export of a design asked for by a member (ADR 0036): done in the background by <see cref="CanvaExportWorker"/>, as that member. Its pages
/// are media kept with the content, out of the library.
/// </summary>
internal sealed class CanvaExport : IOrganizationOwned
{
    public const int TitleMaxLength = 200;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public string DesignId { get; set; } = "";

    public string Title { get; set; } = "";

    public bool IsVideo { get; set; }

    /// <summary>« Copier dans la médiathèque » (medias.md, rule 22): the pages are imported into the library, not kept with a content.</summary>
    public bool ToLibrary { get; set; }

    /// <summary>The person closed it in the panel that follows the copies into the library (medias.md, rule 26).</summary>
    public bool Closed { get; set; }

    public CanvaExportState State { get; set; }

    public CanvaExportProblem Problem { get; set; }

    /// <summary>The pages Canva announced when it was asked for.</summary>
    public int PageCount { get; set; }

    /// <summary>The media of the pages already kept, in Canva's order.</summary>
    public List<Guid> Pages { get; set; } = [];

    /// <summary>The length of the video of a video design, in seconds.</summary>
    public int VideoSeconds { get; set; }

    public DateTimeOffset RequestedAt { get; set; }

    /// <summary>The member who asked for it: the export is made with their rights.</summary>
    public Guid RequestedBy { get; set; }

    public DateTimeOffset? ExportedAt { get; set; }

    /// <summary>When the design exported was last changed in Canva, as Canva gave it at the export.</summary>
    public DateTimeOffset? DesignUpdatedAt { get; set; }

    public CanvaExportView View() =>
        new(Id, DesignId, State, Pages.Count, PageCount, Pages, IsVideo, VideoSeconds, ExportedAt, Problem, DesignUpdatedAt);
}
