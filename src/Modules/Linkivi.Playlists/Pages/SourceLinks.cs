namespace Linkivi.Playlists.Pages;

/// <summary>
/// What the windows of the base applications need to tell where a media comes from (applications.md, rule 137), given to them as a cascading
/// value: the address of the Immich server, the company's time zone, and whether the person may ask for a copy again.
/// </summary>
public sealed record SourceLinks(string? ImmichAddress, TimeZoneInfo Zone, bool CanEdit)
{
    /// <summary>Where the file opens: Immich, Google Drive, or the design in the page Médias; null when the server is not known any more.</summary>
    public string? Of(Picked.PickedView file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return file.Source switch
        {
            Applications.Canva => $"/media/canva?open={Uri.EscapeDataString(file.FileId)}",
            Applications.Immich => ImmichAddress is null ? null : $"{ImmichAddress.TrimEnd('/')}/photos/{Uri.EscapeDataString(file.FileId)}",
            _ => Google.Contracts.IGoogleFiles.OpenAddress(file.FileId, Google.Contracts.GoogleFileKind.Drive),
        };
    }
}
