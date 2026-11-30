using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Linkivi.Media.Storage;

/// <summary>Settings of the media module: <c>Media:Root</c> is the folder of the files, kept out of the application folder on a server.</summary>
internal sealed class MediaOptions
{
    public string Root { get; set; } = "data/media";
}

/// <summary>The files on the server's disk, under <see cref="MediaOptions.Root"/> (relative to the application's folder when not absolute).</summary>
internal sealed class DiskMediaStorage(IOptions<MediaOptions> options, IHostEnvironment environment) : IMediaStorage
{
    private readonly string root = Path.GetFullPath(options.Value.Root, environment.ContentRootPath);

    public async Task WriteAsync(string key, Stream content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var path = PathOf(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".part";
        try
        {
            await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await content.CopyToAsync(file, cancellationToken).ConfigureAwait(false);
            }

            File.Move(temporary, path);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    public Stream? OpenRead(string key)
    {
        var path = PathOf(key);
        return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true) : null;
    }

    public void Delete(string key) => File.Delete(PathOf(key));

    /// <summary>Keys are built by the module from ids; a key that would leave the root is a bug.</summary>
    private string PathOf(string key)
    {
        var path = Path.GetFullPath(Path.Combine(root, key));
        if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException("The key leaves the media folder.", nameof(key));
        }

        return path;
    }
}
