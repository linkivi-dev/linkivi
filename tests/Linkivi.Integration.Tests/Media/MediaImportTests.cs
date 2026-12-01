using Linkivi.Integration.Tests.Accounts;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Media;

public class MediaImportTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task Two_photos_are_imported_most_recent_first_and_a_pdf_is_refused_with_its_reason()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        var page = await TextAsync(await ImportAsync(owner, ("IMG_2041.jpg", Jpeg(64, 40)), ("Hall.png", Png(30, 50)), ("Rapport annuel.pdf", "%PDF-1.7 rapport"u8.ToArray())));
        var items = await InMediaAsync(host, horizon, db => db.Items.OrderBy(i => i.CreatedAt).ToListAsync(TestContext.Current.CancellationToken));
        var library = await PageAsync(owner, "/media");

        Assert.Contains("2 fichiers importés, 1 refusé(s).", page, StringComparison.Ordinal);
        Assert.Contains("Type non pris en charge", page, StringComparison.Ordinal);
        Assert.Equal(["IMG_2041", "Hall"], items.Select(i => i.Name));
        Assert.Equal((64, 40, "image/jpeg"), (items[0].Width, items[0].Height, items[0].ContentType));
        Assert.Equal((30, 50, "image/png"), (items[1].Width, items[1].Height, items[1].ContentType));
        Assert.True(library.IndexOf("Hall", StringComparison.Ordinal) < library.IndexOf("IMG_2041", StringComparison.Ordinal));
        Assert.Contains("2 médias", library, StringComparison.Ordinal);
        Assert.Contains("64 × 40", library, StringComparison.Ordinal);
        Assert.Equal(4, Directory.GetFiles(host.MediaRoot, "*", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public async Task Each_refused_file_says_why_and_nothing_is_kept()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var heavy = new byte[(25 * 1024 * 1024) + 1];
        Jpeg(10, 10).CopyTo(heavy, 0);
        var cut = Jpeg(200, 200)[..300];

        var page = await TextAsync(await ImportAsync(owner,
            ("logo.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8.ToArray()),
            ("Panorama.jpg", heavy),
            ("photo-coupee.jpg", cut),
            ("Bande.png", Png(8001, 4))));

        Assert.Contains("Aucun fichier n'a été importé.", page, StringComparison.Ordinal);
        Assert.Contains("Type non pris en charge", page, StringComparison.Ordinal);
        Assert.Contains("Fichier trop lourd", page, StringComparison.Ordinal);
        Assert.Contains("Fichier illisible", page, StringComparison.Ordinal);
        Assert.Contains("Image trop grande", page, StringComparison.Ordinal);
        Assert.Contains("Importer des images et des vidéos", page, StringComparison.Ordinal);
        Assert.Equal(0, await InMediaAsync(host, horizon, db => db.Items.CountAsync(TestContext.Current.CancellationToken)));
        Assert.False(Directory.Exists(host.MediaRoot) && Directory.EnumerateFiles(host.MediaRoot, "*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public async Task More_than_twenty_files_or_none_are_refused_before_reading_them()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var image = Png(4, 4);

        var many = await TextAsync(await ImportAsync(owner, Enumerable.Range(1, 21).Select(i => ($"photo-{i}.png", image)).ToArray()));
        var none = await TextAsync(await ImportAsync(owner));

        Assert.Contains("20 fichiers au plus par import.", many, StringComparison.Ordinal);
        Assert.Contains("Choisissez au moins un fichier.", none, StringComparison.Ordinal);
        Assert.Equal(0, await InMediaAsync(host, horizon, db => db.Items.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task An_import_of_twenty_heavy_files_is_read_to_the_end()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var heavy = new byte[20 * 1024 * 1024];
        Png(4, 4).CopyTo(heavy, 0);

        var response = await ImportAsync(owner, ("Plan 1.png", heavy), ("Plan 2.png", heavy), ("Plan 3.png", heavy));

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("3 fichiers importés.", await TextAsync(response), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_photo_taken_sideways_is_stored_upright_with_a_thumbnail()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        await ImportAsync(owner, ("Façade.jpg", JpegTurnedRight(80, 40)));
        var item = await InMediaAsync(host, horizon, db => db.Items.SingleAsync(TestContext.Current.CancellationToken));
        var file = await owner.GetByteArrayAsync(new Uri($"/media/{item.Id}", UriKind.Relative), TestContext.Current.CancellationToken);
        var thumbnail = await owner.GetByteArrayAsync(new Uri($"/media/{item.Id}/thumbnail", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(("Façade", 40, 80), (item.Name, item.Width, item.Height));
        using var codec = SKCodec.Create(new MemoryStream(file));
        Assert.Equal((40, 80, SKEncodedOrigin.TopLeft), (codec.Info.Width, codec.Info.Height, codec.EncodedOrigin));
        using var small = SKCodec.Create(new MemoryStream(thumbnail));
        Assert.Equal((SKEncodedImageFormat.Jpeg, 40, 80), (small.EncodedFormat, small.Info.Width, small.Info.Height));
    }

    [Fact]
    public async Task A_big_photo_gets_a_thumbnail_four_hundred_pixels_wide()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        await ImportAsync(owner, ("Siège.png", Png(1600, 900)));
        var id = await InMediaAsync(host, horizon, db => db.Items.Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));
        var thumbnail = await owner.GetByteArrayAsync(new Uri($"/media/{id}/thumbnail", UriKind.Relative), TestContext.Current.CancellationToken);

        using var codec = SKCodec.Create(new MemoryStream(thumbnail));
        Assert.Equal((400, 225), (codec.Info.Width, codec.Info.Height));
    }
}
