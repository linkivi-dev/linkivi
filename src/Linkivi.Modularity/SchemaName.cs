using System.Text.RegularExpressions;

namespace Linkivi.Modularity;

public static partial class SchemaName
{
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    private static readonly string[] Reserved = ["public", "information_schema"];

    /// <summary>
    /// A schema name is lowercase snake_case, starts with a letter, is at most 63 characters
    /// (PostgreSQL limit) and is neither <c>public</c> nor a system schema.
    /// </summary>
    public static bool IsValid(string? name) =>
        name is { Length: > 0 and <= 63 }
        && Pattern().IsMatch(name)
        && !name.StartsWith("pg_", StringComparison.Ordinal)
        && !Reserved.Contains(name);

    public static void EnsureValid(string? name)
    {
        if (!IsValid(name))
        {
            throw new ArgumentException(
                $"Invalid module schema name '{name}': use lowercase snake_case, not 'public' nor a system schema.",
                nameof(name));
        }
    }

    [GeneratedRegex("^[a-z][a-z0-9_]*\\z")]
    private static partial Regex Pattern();
}
