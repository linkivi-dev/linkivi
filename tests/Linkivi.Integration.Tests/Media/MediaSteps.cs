using System.Net.Http.Headers;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace Linkivi.Integration.Tests.Media;

/// <summary>Images made on the fly, the import form posted as a browser does, the media table read back.</summary>
internal static class MediaSteps
{
    public static byte[] Png(int width, int height) => Encode(width, height, SKEncodedImageFormat.Png);

    public static byte[] Jpeg(int width, int height) => Encode(width, height, SKEncodedImageFormat.Jpeg);

    /// <summary>A JPEG whose EXIF says « turn 90° clockwise » (orientation 6), as phones write them.</summary>
    public static byte[] JpegTurnedRight(int width, int height)
    {
        var jpeg = Jpeg(width, height);
        byte[] tiff = [0x4D, 0x4D, 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08, 0x00, 0x01, 0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, 0x00, 0x06, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];
        var payload = "Exif\0\0"u8.ToArray().Concat(tiff).ToArray();
        var length = payload.Length + 2;
        byte[] segment = [0xFF, 0xE1, (byte)(length >> 8), (byte)length, .. payload];
        return [.. jpeg[..2], .. segment, .. jpeg[2..]];
    }

    /// <summary>Posts the import form with these files; the response is the page shown after it (the library, when every file was taken).</summary>
    public static async Task<HttpResponseMessage> ImportAsync(HttpClient client, params (string Name, byte[] Content)[] files)
    {
        var token = await AccountsHost.FormTokenAsync(client, "/media?import=true");
        using var form = new MultipartFormDataContent
        {
            { new StringContent("import-media"), "_handler" },
            { new StringContent(token), "__RequestVerificationToken" },
        };
        foreach (var (name, content) in files)
        {
            var file = new ByteArrayContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "files", name);
        }

        var response = await client.PostAsync(new Uri("/media?import=true", UriKind.Relative), form, TestContext.Current.CancellationToken);
        return response.Headers.Location is { } next
            ? await client.GetAsync(next, TestContext.Current.CancellationToken)
            : response;
    }

    /// <summary>
    /// A file that starts like an MP4 and that the fake converter reads (Media:Converter = Fake):
    /// « duration=42 width=1080 height=1920 », « unreadable », « broken », « wait=1500 ».
    /// </summary>
    public static byte[] FakeVideo(string description = "") =>
        [0, 0, 0, 0x18, .. "ftypisom"u8.ToArray(), 0, 0, 2, 0, .. System.Text.Encoding.ASCII.GetBytes(" fake-video " + description + " ")];

    /// <summary>Waits until the conversion of this video ended, well or badly; its row after it.</summary>
    public static async Task<MediaItem> ConvertedAsync(AccountsHost host, Guid organization, Guid id)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var item = await InMediaAsync(host, organization, db => db.Items.AsNoTracking().SingleAsync(i => i.Id == id, TestContext.Current.CancellationToken));
            if (item.State != MediaState.Converting)
            {
                return item;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException($"Video {id} is still being converted.");
    }

    public static async Task<T> InMediaAsync<T>(AccountsHost host, Guid organization, Func<MediaDbContext, Task<T>> work)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await work(scope.ServiceProvider.GetRequiredService<MediaDbContext>());
    }

    private static byte[] Encode(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.SteelBlue);
            using var paint = new SKPaint { Color = SKColors.Orange };
            canvas.DrawRect(0, 0, width / 2f, height / 2f, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }
}
