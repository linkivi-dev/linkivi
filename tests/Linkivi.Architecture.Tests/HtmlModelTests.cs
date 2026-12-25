using Linkivi.Playlists.HtmlPages;

namespace Linkivi.Architecture.Tests;

/// <summary>Every model of Page HTML (applications.md, rule 141) is in one group, with its page, its pictures and its name.</summary>
public class HtmlModelTests
{
    private static readonly string Folder = Path.Combine(RepositoryFiles.Root, "src/Linkivi.Host/wwwroot/page-models");

    [Fact]
    public void Every_model_has_its_page_its_pictures_and_its_name()
    {
        var models = HtmlModels.Groups.SelectMany(g => g.Models).ToList();
        Assert.Equal(33, models.Distinct().Count());
        Assert.Equal(models.Count, models.Distinct().Count());

        var expected = models.SelectMany(m => new[] { $"{m}.html", $"{m}.fr.webp", $"{m}.en.webp" }).Order(StringComparer.Ordinal);
        Assert.Equal(expected, Directory.EnumerateFiles(Folder).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal));

        var texts = File.ReadAllText(Path.Combine(RepositoryFiles.Root, "src/Modules/Linkivi.Playlists/Resources/Pages/HtmlPageText.resx"));
        Assert.All(models, m => Assert.Contains($"\"Model_{m}\"", texts, StringComparison.Ordinal));
        Assert.All(HtmlModels.Groups, g => Assert.Contains($"\"Group_{g.Group}\"", texts, StringComparison.Ordinal));
    }
}
