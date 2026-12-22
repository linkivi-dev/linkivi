using System.Diagnostics;
using Linkivi.Media.Storage;
using Linkivi.Media.Videos;
using Microsoft.Extensions.Options;

namespace Linkivi.Integration.Tests.Media;

/// <summary>
/// The real converter (spec medias.md, rule 11; ADR 0012) on videos made by ffmpeg itself: ffmpeg must be
/// installed where the tests run (the CI installs it).
/// </summary>
public sealed class FfmpegVideoConverterTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("linkivi-ffmpeg").FullName;
    private readonly FfmpegVideoConverter converter = new(Options.Create(new MediaOptions()));

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public async Task A_large_fast_webm_becomes_an_mp4_h264_of_1080p_at_30_images_per_second()
    {
        var source = await MakeAsync("big.webm", "-f", "lavfi", "-i", "testsrc2=size=2560x1440:rate=60", "-f", "lavfi", "-i", "sine", "-t", "2",
            "-c:v", "libvpx-vp9", "-deadline", "realtime", "-cpu-used", "8", "-c:a", "libopus", "-shortest");
        var target = Path.Combine(folder, "big.mp4");
        var shares = new List<double>();

        var before = await converter.ProbeAsync(source, TestContext.Current.CancellationToken);
        await converter.ConvertAsync(source, target, before!, new Collect(shares), TestContext.Current.CancellationToken);
        var after = await converter.ProbeAsync(target, TestContext.Current.CancellationToken);
        var picture = await converter.FrameAsync(target, 1, TestContext.Current.CancellationToken);

        Assert.Equal((2560, 1440, true, false), (before!.Width, before.Height, before.HasSound, before.KeepsPicture));
        Assert.Equal((1920, 1080, true, true), (after!.Width, after.Height, after.HasSound, after.KeepsPicture && after.KeepsSound));
        Assert.InRange(after.Duration, 1.9, 2.1);
        Assert.NotEmpty(shares);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], picture[..4]);
    }

    [Fact]
    public async Task A_video_filmed_upright_is_turned_upright_and_one_already_right_is_only_checked()
    {
        var right = await MakeAsync("right.mp4", "-f", "lavfi", "-i", "testsrc2=size=1280x720:rate=30", "-f", "lavfi", "-i", "sine", "-t", "1",
            "-c:v", "libx264", "-pix_fmt", "yuv420p", "-c:a", "aac", "-shortest");
        var turned = await MakeAsync("turned.mp4", "-display_rotation", "90", "-i", right, "-c", "copy");
        var (rightOut, turnedOut) = (Path.Combine(folder, "right-out.mp4"), Path.Combine(folder, "turned-out.mp4"));

        var rightProbe = await converter.ProbeAsync(right, TestContext.Current.CancellationToken);
        var turnedProbe = await converter.ProbeAsync(turned, TestContext.Current.CancellationToken);
        await converter.ConvertAsync(right, rightOut, rightProbe!, new Collect([]), TestContext.Current.CancellationToken);
        await converter.ConvertAsync(turned, turnedOut, turnedProbe!, new Collect([]), TestContext.Current.CancellationToken);
        var turnedAfter = await converter.ProbeAsync(turnedOut, TestContext.Current.CancellationToken);

        Assert.True(rightProbe!.KeepsPicture && rightProbe.KeepsSound);
        Assert.Equal((720, 1280, false), (turnedProbe!.Width, turnedProbe.Height, turnedProbe.KeepsPicture));
        Assert.Equal((720, 1280, true), (turnedAfter!.Width, turnedAfter.Height, turnedAfter.KeepsPicture));
        Assert.True((await converter.ProbeAsync(rightOut, TestContext.Current.CancellationToken))!.KeepsPicture);
        Assert.Equal(await ImagesAsync(right), await ImagesAsync(rightOut));
        Assert.NotEqual(await ImagesAsync(turned), await ImagesAsync(turnedOut));
    }

    [Theory]
    [InlineData("camera.mov", "pcm_s16le", "yuv420p")]
    [InlineData("capture.mkv", "libmp3lame", "yuv420p")]
    [InlineData("phone.mp4", "aac", "yuvj420p")]
    public async Task Images_already_right_are_copied_whatever_the_sound_and_the_container(string name, string sound, string pixels)
    {
        var source = await MakeAsync(name, "-f", "lavfi", "-i", "testsrc2=size=1280x720:rate=30", "-f", "lavfi", "-i", "sine", "-t", "1",
            "-c:v", "libx264", "-pix_fmt", pixels, "-c:a", sound, "-shortest");
        var target = Path.Combine(folder, "out.mp4");

        var before = await converter.ProbeAsync(source, TestContext.Current.CancellationToken);
        await converter.ConvertAsync(source, target, before!, new Collect([]), TestContext.Current.CancellationToken);
        var after = await converter.ProbeAsync(target, TestContext.Current.CancellationToken);

        Assert.Equal((true, sound == "aac"), (before!.KeepsPicture, before.KeepsSound));
        Assert.Equal((1280, 720, true, true, true), (after!.Width, after.Height, after.HasSound, after.KeepsPicture, after.KeepsSound));
        Assert.InRange(after.Duration, 0.9, 1.1);
        Assert.Equal(await ImagesAsync(source), await ImagesAsync(target));
    }

    [Theory]
    [InlineData("1280x720", "60", "libx264", "yuv420p")]
    [InlineData("2560x1440", "30", "libx264", "yuv420p")]
    [InlineData("1280x720", "30", "libx264", "yuv422p")]
    [InlineData("1280x720", "30", "mpeg4", "yuv420p")]
    public async Task Images_the_screens_may_not_play_are_encoded(string size, string rate, string codec, string pixels)
    {
        var source = await MakeAsync("other.mp4", "-f", "lavfi", "-i", $"testsrc2=size={size}:rate={rate}", "-t", "0.5", "-c:v", codec, "-pix_fmt", pixels);

        Assert.False((await converter.ProbeAsync(source, TestContext.Current.CancellationToken))!.KeepsPicture);
    }

    /// <summary>What ffmpeg 7.1 (Debian 13) writes when the sound track is almost empty, or ends before the images.</summary>
    [Fact]
    public void The_progress_moves_even_when_ffmpeg_gives_no_time_or_a_time_that_stops()
    {
        var progress = new FfmpegProgress(duration: 8, rate: 30);

        var shares = "frame=0 out_time_us=N/A frame=60 out_time_us=N/A speed=N/A frame=120 out_time_us=975238 frame=60 out_time_us=7000000 frame=400"
            .Split(' ').Select(progress.Read).ToList();

        Assert.Equal([null, null, 0.25, null, null, 0.5, null, null, 0.875, 1], shares);
    }

    [Fact]
    public async Task A_video_whose_sound_ends_at_once_still_shows_its_progress()
    {
        var source = await MakeAsync("silent.mp4", "-f", "lavfi", "-i", "testsrc2=size=2560x1440:rate=30:duration=4", "-f", "lavfi", "-i", "sine=duration=0.02",
            "-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p", "-c:a", "aac");
        var shares = new List<double>();

        var probe = await converter.ProbeAsync(source, TestContext.Current.CancellationToken);
        await converter.ConvertAsync(source, Path.Combine(folder, "silent-out.mp4"), probe!, new Collect(shares), TestContext.Current.CancellationToken);

        Assert.InRange(shares[^1], 0.9, 1);
        Assert.Equal(shares.Order(), shares);
    }

    [Fact]
    public async Task A_file_that_is_not_a_video_cannot_be_read()
    {
        var path = Path.Combine(folder, "notes.mp4");
        await File.WriteAllTextAsync(path, "Ceci n'est pas une vidéo.", TestContext.Current.CancellationToken);

        Assert.Null(await converter.ProbeAsync(path, TestContext.Current.CancellationToken));
    }

    private async Task<string> MakeAsync(string name, params string[] arguments)
    {
        var path = Path.Combine(folder, name);
        var start = new ProcessStartInfo("ffmpeg") { RedirectStandardError = true };
        foreach (var argument in (string[])["-v", "error", "-y", .. arguments, path])
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var errors = await process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.True(process.ExitCode == 0, errors);
        return path;
    }

    /// <summary>A sum of the encoded images: the same before and after only when they were copied.</summary>
    private async Task<string> ImagesAsync(string path)
    {
        var sums = await MakeAsync($"{Guid.NewGuid():N}.sum", "-i", path, "-map", "0:v:0", "-c", "copy", "-bsf:v", "h264_mp4toannexb,filter_units=pass_types=1|5", "-f", "md5");
        return await File.ReadAllTextAsync(sums, TestContext.Current.CancellationToken);
    }

    private sealed class Collect(List<double> shares) : IProgress<double>
    {
        public void Report(double value) => shares.Add(value);
    }
}
