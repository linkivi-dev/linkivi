using Linkivi.Media.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace Linkivi.Media.Videos;

/// <summary>
/// The images of a video side by side, for the bar of the clip (spec applications.md, rule 4 bis; ADR 0018): one
/// picture in the middle of each of <see cref="Frames"/> equal parts, cut at the centre to 3:5.
/// </summary>
internal sealed class VideoFilm(IVideoConverter converter, IMediaStorage storage)
{
    public const int Frames = Linkivi.Media.Contracts.VideoFilmFormat.Frames;
    public const int Width = 60;
    public const int Height = 100;

    /// <summary>The moments of the pictures, in seconds.</summary>
    public static IReadOnlyList<double> Moments(double duration) =>
        Enumerable.Range(0, Frames).Select(i => Math.Round((i + 0.5) * duration / Frames, 3)).ToList();

    /// <summary>Makes and keeps the film of the video at <paramref name="path"/>.</summary>
    public async Task MakeAsync(Guid organization, Guid media, string path, double duration, CancellationToken cancellationToken)
    {
        var pictures = new List<byte[]>();
        foreach (var moment in Moments(duration))
        {
            pictures.Add(await converter.FrameAsync(path, moment, cancellationToken).ConfigureAwait(false));
        }

        var film = Assemble(pictures) ?? throw new VideoConversionException("The pictures of the video cannot be read.");
        await storage.WriteAsync(StorageKeys.Film(organization, media), new MemoryStream(film), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The pictures cut to 3:5 and put side by side, as a JPEG; null when one cannot be read.</summary>
    internal static byte[]? Assemble(IReadOnlyList<byte[]> pictures)
    {
        using var film = new SKBitmap(Width * pictures.Count, Height);
        using (var canvas = new SKCanvas(film))
        using (var paint = new SKPaint())
        {
            for (var i = 0; i < pictures.Count; i++)
            {
                using var data = SKData.CreateCopy(pictures[i]);
                using var codec = SKCodec.Create(data);
                using var picture = codec is null ? null : SKBitmap.Decode(codec);
                if (picture is null)
                {
                    return null;
                }

                var (w, h) = picture.Width * Height > picture.Height * Width
                    ? (picture.Height * Width / (float)Height, (float)picture.Height)
                    : (picture.Width, picture.Width * Height / (float)Width);
                var source = SKRect.Create((picture.Width - w) / 2, (picture.Height - h) / 2, w, h);
                using var image = SKImage.FromBitmap(picture);
                canvas.DrawImage(image, source, SKRect.Create(i * Width, 0, Width, Height), new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
            }
        }

        using var encoded = SKImage.FromBitmap(film).Encode(SKEncodedImageFormat.Jpeg, 80);
        return encoded.ToArray();
    }
}

/// <summary>Makes, once, the film of the videos imported before films existed (ADR 0018), one after the other.</summary>
internal sealed partial class VideoFilmCatchUp(IServiceScopeFactory scopes, IMediaStorage storage, VideoFilm films, ILogger<VideoFilmCatchUp> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        List<(Guid Id, Guid Organization, double Duration, string Extension)> videos;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            videos = (await scope.ServiceProvider.GetRequiredService<MediaDbContext>().Items.IgnoreQueryFilters().AsNoTracking()
                .Where(i => i.Kind == MediaKind.Video && i.State == MediaState.Ready && i.Duration > 0)
                .Select(i => new { i.Id, i.OrganizationId, i.Duration, i.Extension }).ToListAsync(stoppingToken).ConfigureAwait(false))
                .Where(v => storage.LocalFile(StorageKeys.Film(v.OrganizationId, v.Id)) is null)
                .Select(v => (v.Id, v.OrganizationId, v.Duration!.Value, v.Extension)).ToList();
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            LogListFailed(error);
            return;
        }

        foreach (var (id, organization, duration, extension) in videos)
        {
            if (storage.LocalFile(StorageKeys.File(organization, id, extension)) is not { } path)
            {
                continue;
            }

            try
            {
                await films.MakeAsync(organization, id, path, duration, stoppingToken).ConfigureAwait(false);
                if (storage.LocalFile(StorageKeys.File(organization, id, extension)) is null)
                {
                    // Deleted while its film was being made.
                    await storage.DeleteAsync(StorageKeys.Film(organization, id), stoppingToken).ConfigureAwait(false);
                }
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error, id);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The videos without their film could not be listed.")]
    private partial void LogListFailed(Exception error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The film of video {MediaId} could not be made.")]
    private partial void LogFailed(Exception error, Guid mediaId);
}
