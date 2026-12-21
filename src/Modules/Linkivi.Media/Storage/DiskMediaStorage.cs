using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Linkivi.Media.Storage;

/// <summary>Settings of the media module: <c>Media:Root</c> is the folder of the files, kept out of the application folder on a server.</summary>
internal sealed class MediaOptions
{
    public string Root { get; set; } = "data/media";

    /// <summary>« Ffmpeg » on a server; « Fake » for the tests (ADR 0012).</summary>
    public string Converter { get; set; } = "Ffmpeg";

    /// <summary>« S3 » on a server; « Fake » for the tests and the demo: a folder that stands for the object store (ADR 0041).</summary>
    public string ObjectStore { get; set; } = "S3";

    public string Ffmpeg { get; set; } = "ffmpeg";

    public string Ffprobe { get; set; } = "ffprobe";
}

/// <summary>The files on the server's disk, under <see cref="MediaOptions.Root"/> (relative to the application's folder when not absolute).</summary>
internal sealed class DiskMediaStorage(IOptions<MediaOptions> options, IHostEnvironment environment)
{
    private readonly string root = Path.GetFullPath(options.Value.Root, environment.ContentRootPath);

    /// <summary>The folder of the files.</summary>
    public string Root => root;

    /// <summary>Under the root, so that a converted video is moved into place, not copied.</summary>
    public string WorkFolder => Directory.CreateDirectory(Path.Combine(root, ".work")).FullName;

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

            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    public void MoveIn(string key, string file)
    {
        var path = PathOf(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Move(file, path, overwrite: true);
    }

    public Stream? OpenRead(string key)
    {
        var path = PathOf(key);
        return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true) : null;
    }

    /// <summary>Nothing to do when the file was never written (a video deleted before its conversion ended).</summary>
    public void Delete(string key)
    {
        var path = PathOf(key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public void DeleteOrganization(Guid organizationId)
    {
        var folder = PathOf(organizationId.ToString("N"));
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    public string? LocalFile(string key)
    {
        var path = PathOf(key);
        return File.Exists(path) ? path : null;
    }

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
