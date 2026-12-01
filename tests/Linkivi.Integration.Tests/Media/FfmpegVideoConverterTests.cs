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

        Assert.Equal((2560, 1440, true, false), (before!.Width, before.Height, before.HasSound, before.Ready));
        Assert.Equal((1920, 1080, true, true), (after!.Width, after.Height, after.HasSound, after.Ready));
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

        Assert.True(rightProbe!.Ready);
        Assert.Equal((720, 1280, false), (turnedProbe!.Width, turnedProbe.Height, turnedProbe.Ready));
        Assert.Equal((720, 1280, true), (turnedAfter!.Width, turnedAfter.Height, turnedAfter.Ready));
        Assert.True((await converter.ProbeAsync(rightOut, TestContext.Current.CancellationToken))!.Ready);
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

    private sealed class Collect(List<double> shares) : IProgress<double>
    {
        public void Report(double value) => shares.Add(value);
    }
}
