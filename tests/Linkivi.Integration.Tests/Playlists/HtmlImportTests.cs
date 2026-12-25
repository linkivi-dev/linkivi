using System.Text;
using Linkivi.Playlists.HtmlPages;
using static Linkivi.Integration.Tests.Playlists.HtmlPageSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>What a page imported may be (applications.md, rule 142).</summary>
public class HtmlImportTests
{
    private static async Task<HtmlImported> ReadAsync(string name, byte[] content)
    {
        using var stream = new MemoryStream(content);
        return await HtmlImport.ReadAsync(name, stream, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_zip_keeps_its_folders_from_the_highest_index_and_forgets_what_a_computer_adds()
    {
        var read = await ReadAsync("site.zip", Zip(
            ("site/index.html", "<h1>Oui</h1>"), ("site/img/logo.svg", "<svg/>"), ("site/plus/index.html", "<h1>Non</h1>"), ("__MACOSX/site/._index.html", "x"), ("site/.DS_Store", "x")));

        Assert.Null(read.Refusal);
        Assert.Equal("<h1>Oui</h1>", read.Package!.Html);
        Assert.Equal(["img/logo.svg", "plus/index.html"], read.Package.Files.Keys.Order());
        Assert.Equal("<h1>Oui</h1><svg/><h1>Non</h1>".Length, read.Size);
    }

    [Fact]
    public async Task An_old_page_keeps_its_accents() =>
        Assert.Equal("<p>Été, l’œuvre à 5 €</p>", (await ReadAsync("page.htm", CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetBytes("<p>Été, l’œuvre à 5 €</p>"))).Package!.Html);

    [Fact]
    public async Task A_zip_made_on_a_command_line_is_read() =>
        Assert.Equal(["a.png"], (await ReadAsync("site.zip", Zip(("./index.html", "<h1/>"), ("./a.png", "x")))).Package!.Files.Keys);

    [Fact]
    public async Task A_path_that_leaves_the_folder_is_never_kept() =>
        Assert.Equal(["a.png"], (await ReadAsync("site.zip", Zip(("index.html", "<h1/>"), ("../a.png", "x"), ("b/../../c.png", "x"), ("a.png", "x")))).Package!.Files.Keys);

    [Theory]
    [InlineData("programme.exe")]
    [InlineData("script.php")]
    public async Task A_program_is_refused(string path) =>
        Assert.Equal(HtmlImportRefusal.FileRefused, (await ReadAsync("site.zip", Zip(("index.html", "<h1/>"), (path, "x")))).Refusal);

    [Fact]
    public async Task What_cannot_be_read_has_no_index_or_is_too_heavy_is_said()
    {
        var unreadable = await ReadAsync("site.zip", [1, 2, 3]);
        var noIndex = await ReadAsync("site.zip", Zip(("accueil.html", "<h1/>")));
        // A few kilobytes that become 21 MB.
        var bomb = await ReadAsync("site.zip", Zip(("index.html", "<h1/>"u8.ToArray()), ("a.png", new byte[21 * 1024 * 1024])));

        Assert.Equal(HtmlImportRefusal.Unreadable, unreadable.Refusal);
        Assert.Equal(HtmlImportRefusal.NoIndex, noIndex.Refusal);
        Assert.Equal(HtmlImportRefusal.TooHeavy, bomb.Refusal);
    }

    [Fact]
    public void A_file_keeps_the_type_of_its_name_whatever_is_sent_and_bad_bytes_are_refused()
    {
        HtmlPackage Page(string data) => new("<h1/>", "", "", new Dictionary<string, HtmlFile> { ["a.png"] = new("text/html", data) });

        var kept = HtmlPageLibrary.Check(Page("AAAA"), null);

        Assert.Equal((HtmlPageOutcome.Done, "image/png", 8L), (kept.Outcome, kept.Package!.Files["a.png"].Type, kept.Size));
        Assert.Equal(HtmlPageOutcome.Unreadable, HtmlPageLibrary.Check(Page("\" onload=\""), null).Outcome);
        Assert.Equal(HtmlPageOutcome.Unreadable, HtmlPageLibrary.Check(new("<h1/>", "", "", new Dictionary<string, HtmlFile> { ["a.png"] = new("image/png", null) }), null).Outcome);
    }
}
