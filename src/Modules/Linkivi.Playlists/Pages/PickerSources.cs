using Linkivi.Canva.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;

namespace Linkivi.Playlists.Pages;

/// <summary>What the add window of the base applications shows of the sources (applications.md, rules 131 and 132): only the tab open is read.</summary>
public sealed record PickerSources
{
    public const string Library = "library";

    /// <summary>The sources installed and on, in the order of the page Médias; empty leaves the window without tabs.</summary>
    public IReadOnlyList<string> All { get; init; } = [];

    /// <summary>The tab open: <see cref="Library"/> or one of <see cref="All"/>.</summary>
    public string Current { get; init; } = Library;

    /// <summary>The window has just been opened: what an earlier one had ticked is forgotten.</summary>
    public bool Fresh { get; init; }

    /// <summary>What the page ticks joins the choice: the media being changed, a file just imported or just picked in Google's window.</summary>
    public bool Take { get; init; }

    public CanvaDesignList Designs { get; init; } = new(CanvaReach.Ready, []);

    public ImmichAlbumList Albums { get; init; } = new(ImmichReach.Ready, []);

    /// <summary>The album open; null shows the albums.</summary>
    public ImmichAlbumPage? Album { get; init; }

    public int Count { get; init; } = IImmichAlbums.Page;

    public GoogleFileList Files { get; init; } = new(GoogleReach.Ready, []);

    /// <summary>What is ticked at first: the media being changed, or the files just picked in Google's window.</summary>
    public IReadOnlyList<string> Ticked { get; init; } = [];

    /// <summary>The page shown of the Canva design being changed, from 1.</summary>
    public int Page { get; init; } = 1;

    /// <summary>How many files picked in Google's window could not be read.</summary>
    public int Refused { get; init; }

    /// <summary>No room left in the offer: nothing new can be copied, and what the person may do (rule 134).</summary>
    public ImportNote? Full { get; init; }

    public static string NameOf(string source) => source switch
    {
        Applications.Canva => "Canva",
        Applications.Immich => "Immich",
        _ => "Google Drive",
    };
}
