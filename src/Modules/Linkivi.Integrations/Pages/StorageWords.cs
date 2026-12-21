using System.Globalization;
using Linkivi.Media.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Integrations.Pages;

/// <summary>Sizes and shares of the storage of the media, as the console writes them.</summary>
public static class StorageWords
{
    public static string Size(long bytes, IStringLocalizer t)
    {
        var culture = CultureInfo.CurrentCulture;
        return bytes switch
        {
            < 1024 => t["Bytes_B", bytes],
            < 1024 * 1024 => t["Bytes_KB", Math.Round(bytes / 1024d).ToString("0", culture)],
            < 1024L * 1024 * 1024 => t["Bytes_MB", (bytes / (1024d * 1024)).ToString("0.#", culture)],
            _ => t["Bytes_GB", (bytes / (1024d * 1024 * 1024)).ToString("0.#", culture)],
        };
    }

    /// <summary>How far the move went, in whole percent.</summary>
    public static int Share(MediaStorageUse use) => use.ToMove == 0 ? 100 : Math.Min(100, 100 * use.Moved / use.ToMove);
}
