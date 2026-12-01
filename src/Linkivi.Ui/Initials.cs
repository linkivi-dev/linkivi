namespace Linkivi.Ui;

public static class Initials
{
    /// <summary>The first letters of the first two words, for the round or square avatars: « Claire Martin » → « CM ».</summary>
    public static string Of(string name) =>
        string.Concat((name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(word => char.ToUpperInvariant(word[0])));
}
