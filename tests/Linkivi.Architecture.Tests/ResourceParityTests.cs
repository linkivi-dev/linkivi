using System.Xml.Linq;

namespace Linkivi.Architecture.Tests;

/// <summary>
/// Every visible text exists in English (neutral resource) and in French, with the same keys
/// and no empty value.
/// </summary>
public class ResourceParityTests
{
    private static readonly string[] Languages = ["fr"];

    [Fact]
    public void Every_resource_has_all_languages_with_the_same_keys()
    {
        var neutral = RepositoryFiles.Under("src", ".resx")
            .Where(f => Path.GetFileNameWithoutExtension(f).IndexOf('.', StringComparison.Ordinal) < 0)
            .ToList();
        Assert.NotEmpty(neutral);

        var problems = new List<string>();
        foreach (var file in neutral)
        {
            var keys = Keys(file, problems);
            foreach (var language in Languages)
            {
                var translated = Path.ChangeExtension(file, $".{language}.resx");
                if (!File.Exists(translated))
                {
                    problems.Add($"{RepositoryFiles.Relative(file)}: no {language} translation");
                    continue;
                }

                var translatedKeys = Keys(translated, problems);
                problems.AddRange(keys.Except(translatedKeys).Select(k => $"{RepositoryFiles.Relative(translated)}: missing '{k}'"));
                problems.AddRange(translatedKeys.Except(keys).Select(k => $"{RepositoryFiles.Relative(translated)}: extra '{k}'"));
            }
        }

        Assert.Empty(problems);
    }

    private static HashSet<string> Keys(string file, List<string> problems)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var data in XDocument.Load(file).Root!.Elements("data"))
        {
            var name = (string)data.Attribute("name")!;
            keys.Add(name);
            if (string.IsNullOrWhiteSpace((string?)data.Element("value")))
            {
                problems.Add($"{RepositoryFiles.Relative(file)}: empty '{name}'");
            }
        }

        return keys;
    }
}
