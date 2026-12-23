using System.Collections.Concurrent;

namespace Linkivi.Screens.Remote;

/// <summary>How the request of an image of a screen ended (ecrans.md, rule 58).</summary>
internal enum ShotOutcome
{
    Taken,

    /// <summary>The app of the device is older than this function.</summary>
    Unsupported,
    Failed,

    /// <summary>No image within <see cref="ScreenShots.Wait"/>.</summary>
    Late,
}

internal sealed record Shot(ShotOutcome Outcome, byte[] Image)
{
    public static Shot Without(ShotOutcome outcome) => new(outcome, []);
}

/// <summary>
/// The images asked from the screens (rule 58; ADR 0051): one at a time per screen, given to those who wait for it, never stored. In memory,
/// like the streams of the devices, since there is one server.
/// </summary>
internal sealed class ScreenShots
{
    public const int MaxBytes = 1024 * 1024;

    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(20);

    private readonly ConcurrentDictionary<Guid, Asked> asked = new();

    /// <summary>The image of the screen; <paramref name="order"/> asks the device, unless an image is already on its way.</summary>
    public async Task<Shot> AskAsync(Guid screenId, Action<Guid> order, TimeProvider clock, CancellationToken cancellationToken = default)
    {
        var mine = new Asked(Guid.CreateVersion7());
        var current = asked.GetOrAdd(screenId, mine);
        if (current == mine)
        {
            order(mine.Id);
            _ = EndAsync(screenId, mine, clock);
        }

        return await current.Answer.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The request lasts until its answer or <see cref="Wait"/>, whoever still waits for it: the first to ask may have left.</summary>
    private async Task EndAsync(Guid screenId, Asked mine, TimeProvider clock)
    {
        try
        {
            await mine.Answer.Task.WaitAsync(Wait, clock).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            mine.Answer.TrySetResult(Shot.Without(ShotOutcome.Late));
        }
        finally
        {
            asked.TryRemove(new(screenId, mine));
        }
    }

    /// <summary>What the device answers; false when nobody waits for it any more.</summary>
    public bool Answer(Guid screenId, Guid id, Shot shot) =>
        asked.TryGetValue(screenId, out var waiting) && waiting.Id == id && waiting.Answer.TrySetResult(shot);

    public bool IsAsked(Guid screenId, Guid id) => asked.TryGetValue(screenId, out var waiting) && waiting.Id == id;

    /// <summary>The first bytes of a JPEG: nothing else is accepted from a device.</summary>
    public static bool IsJpeg(ReadOnlySpan<byte> image) => image is [0xFF, 0xD8, 0xFF, ..];

    private sealed record Asked(Guid Id)
    {
        public TaskCompletionSource<Shot> Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

/// <summary>How far each screen is in taking all its files again (rule 57), as it last said; in memory, forgotten after a while.</summary>
internal sealed class RefreshProgress(TimeProvider clock)
{
    private static readonly TimeSpan Silent = TimeSpan.FromMinutes(2);

    private readonly ConcurrentDictionary<Guid, (int Percent, DateTimeOffset At)> said = new();

    public void Say(Guid commandId, int percent)
    {
        var now = clock.GetUtcNow();
        foreach (var (id, last) in said)
        {
            if (now - last.At > Silent)
            {
                said.TryRemove(id, out _);
            }
        }

        said[commandId] = (Math.Clamp(percent, 0, 100), now);
    }

    /// <summary>From 0 to 99 while it goes on; null when it is over, or the device says nothing any more.</summary>
    public int? Of(Guid commandId) =>
        said.TryGetValue(commandId, out var last) && last.Percent < 100 && clock.GetUtcNow() - last.At <= Silent ? last.Percent : null;
}
