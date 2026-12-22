using System.Globalization;
using System.Text.Json;
using Linkivi.Google.Contracts;

namespace Linkivi.Google;

/// <summary>
/// The files of Google Drive Linkivi takes (applications.md, rule 130): the images and the videos of the media library, and the PDFs. Google
/// says the type; the import then recognizes the file by its content.
/// </summary>
internal static class DriveFormats
{
    /// <summary>The fields of the Drive API that describe an image, a video or a PDF.</summary>
    public const string Fields = "size,videoMediaMetadata(durationMillis)";

    private static readonly Dictionary<string, (DriveForm Form, string Extension)> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = (DriveForm.Image, ".jpg"),
        ["image/png"] = (DriveForm.Image, ".png"),
        ["image/gif"] = (DriveForm.Image, ".gif"),
        ["image/webp"] = (DriveForm.Image, ".webp"),
        ["video/mp4"] = (DriveForm.Video, ".mp4"),
        ["video/x-m4v"] = (DriveForm.Video, ".m4v"),
        ["video/quicktime"] = (DriveForm.Video, ".mov"),
        ["video/webm"] = (DriveForm.Video, ".webm"),
        ["video/x-matroska"] = (DriveForm.Video, ".mkv"),
        ["video/x-msvideo"] = (DriveForm.Video, ".avi"),
        ["video/avi"] = (DriveForm.Video, ".avi"),
        ["application/pdf"] = (DriveForm.Pdf, ".pdf"),
    };

    public static bool Takes(string type) => Types.ContainsKey(type);

    /// <summary>An image, a video or a PDF as the Drive API describes it.</summary>
    public static GoogleFound Read(string fileId, string name, DateTimeOffset? changed, string type, JsonElement file)
    {
        var (form, extension) = Types[type];
        return new GoogleFound(fileId, name, changed, GoogleFileKind.Drive)
        {
            Form = form,
            Extension = extension,
            Size = Number(file, "size"),
            Seconds = file.TryGetProperty("videoMediaMetadata", out var video) ? Number(video, "durationMillis") / 1000.0 : 0,
        };
    }

    /// <summary>Google writes its large numbers as text.</summary>
    private static long Number(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        && long.TryParse(value.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;
}
