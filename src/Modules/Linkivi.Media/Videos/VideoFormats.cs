namespace Linkivi.Media.Videos;

/// <summary>Recognizes a video by the first bytes of its file, never by its name (spec medias.md, rule 11).</summary>
internal static class VideoFormats
{
    /// <summary>Enough of the start of a file to recognize an image or a video.</summary>
    public const int HeadLength = 64;

    private static readonly string[] QuickTimeAtoms = ["moov", "wide", "mdat", "free", "skip"];

    /// <summary>« MP4 », « MOV », « M4V », « WEBM », « MKV » or « AVI »; null when the file is not a video we take.</summary>
    public static string? Recognize(ReadOnlySpan<byte> head)
    {
        if (head.Length >= 12 && head[4..8].SequenceEqual("ftyp"u8))
        {
            var brand = System.Text.Encoding.ASCII.GetString(head[8..12]);
            return brand switch
            {
                "qt  " => "MOV",
                "M4V " or "M4VH" or "M4VP" => "M4V",
                _ => "MP4",
            };
        }

        if (head.Length >= 8 && QuickTimeAtoms.Contains(System.Text.Encoding.ASCII.GetString(head[4..8]), StringComparer.Ordinal))
        {
            return "MOV";
        }

        if (head.StartsWith(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }))
        {
            return head.IndexOf("webm"u8) >= 0 ? "WEBM" : "MKV";
        }

        return head.Length >= 12 && head[..4].SequenceEqual("RIFF"u8) && head[8..12].SequenceEqual("AVI "u8) ? "AVI" : null;
    }
}
