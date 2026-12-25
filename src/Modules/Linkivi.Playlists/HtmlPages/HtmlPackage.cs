using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Linkivi.Playlists.HtmlPages;

/// <summary>A file of a page: its type and its bytes, in base 64. Sent by the editor without them, it is the one already saved.</summary>
public sealed record HtmlFile(string Type, string? Data);

/// <summary>What a page is made of (ADR 0053): its three codes and its files by path. The player and the previews read it as it is.</summary>
public sealed record HtmlPackage(string Html, string Css, string Js, IReadOnlyDictionary<string, HtmlFile> Files)
{
    /// <summary>The heaviest page, code and files (applications.md, rule 142).</summary>
    public const long MaxBytes = 20 * 1024 * 1024;

    /// <summary>The longest code, the three parts together: more is a file, not something to write.</summary>
    public const int MaxCode = 2 * 1024 * 1024;

    public const int MaxFiles = 500;

    /// <summary>The longest <see cref="Still"/>; a longer one is not kept.</summary>
    public const int MaxStill = 500_000;

    /// <summary>What the page showed when it was saved: the thumbnails draw it, their script being off.</summary>
    public string? Still { get; init; }

    /// <summary>What a thumbnail needs: no script when the still is there, no video, no sound, no heavy picture.</summary>
    public HtmlPackage ForThumbnail() => new(Html, Css, "", Files.Where(f => IsLight(f.Value)).ToDictionary()) { Still = Still };

    private static bool IsLight(HtmlFile file) =>
        file.Data is { Length: < 4 * 1024 * 1024 }
        && !file.Type.StartsWith("video/", StringComparison.Ordinal) && !file.Type.StartsWith("audio/", StringComparison.Ordinal) && file.Type != "text/javascript";

    /// <summary>The largest request that carries a page: its files in base 64, and its code.</summary>
    public const long MaxRequestBytes = (MaxBytes * 4 / 3) + (4 * 1024 * 1024);

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    [JsonIgnore]
    public int CodeBytes => Encoding.UTF8.GetByteCount(Html) + Encoding.UTF8.GetByteCount(Css) + Encoding.UTF8.GetByteCount(Js);
}
