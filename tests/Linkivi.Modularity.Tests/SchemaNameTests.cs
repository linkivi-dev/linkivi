namespace Linkivi.Modularity.Tests;

public class SchemaNameTests
{
    [Theory]
    [InlineData("screens")]
    [InlineData("media_library")]
    [InlineData("a1")]
    public void Accepts_lowercase_snake_case(string name) => Assert.True(SchemaName.IsValid(name));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Screens")]
    [InlineData("1screens")]
    [InlineData("media-library")]
    [InlineData("public")]
    [InlineData("information_schema")]
    [InlineData("pg_catalog")]
    public void Rejects_invalid_or_reserved_names(string? name) => Assert.False(SchemaName.IsValid(name));

    [Fact]
    public void Rejects_names_longer_than_postgres_limit() =>
        Assert.False(SchemaName.IsValid(new string('a', 64)));
}
