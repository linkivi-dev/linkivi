namespace Linkivi.Immich;

/// <summary>A file of the fake Immich that stops at its half, as long as the test wants, or for good.</summary>
internal sealed class HeldFile(byte[] content, Func<bool> holds, Func<bool> cuts) : MemoryStream(content, writable: false)
{
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var half = Length / 2;
        if (Position >= half)
        {
            if (cuts())
            {
                throw new IOException("The fake Immich stops in the middle of this file.");
            }

            while (holds())
            {
                await Task.Delay(20, cancellationToken).ConfigureAwait(false);
            }

            return await base.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        return await base.ReadAsync(buffer[..(int)Math.Min(buffer.Length, half - Position)], cancellationToken).ConfigureAwait(false);
    }
}
