namespace Linkivi.Architecture.Tests;

public class FileSizeTests
{
    private const int MaxLines = 500;

    [Fact]
    public void No_source_file_exceeds_the_limit()
    {
        var tooLong = RepositoryFiles.Under("src", ".cs", ".razor", ".css", ".ts", ".js")
            .Concat(RepositoryFiles.Under("tests", ".cs"))
            .Where(f => !RepositoryFiles.Relative(f).Contains("/Migrations/", StringComparison.Ordinal))
            .Select(f => (File: RepositoryFiles.Relative(f), Lines: File.ReadLines(f).Count()))
            .Where(f => f.Lines > MaxLines)
            .Select(f => $"{f.File}: {f.Lines} lines")
            .ToList();

        Assert.Empty(tooLong);
    }
}
