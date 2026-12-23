using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Linkivi.Monitoring.Errors;

/// <summary>
/// Takes out of an error what may name a client or open a door: quoted text, values in parentheses after « = », e-mail and network
/// addresses, identifiers, long tokens (administration.md, rule 35). Types, methods and lines stay: they are enough to find the fault.
/// </summary>
internal static partial class Redaction
{
    public const int DetailMaxLength = 8000;
    public const int MessageMaxLength = 500;

    /// <summary>What is read of a message; the rest is thrown away.</summary>
    private const int Read = 2000;

    public static string KeyOf(params string?[] parts) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', parts))))[..32];

    public static string Text(string text)
    {
        var clean = Secret().Replace((text.Length > Read ? text[..Read] : text).Replace("\0", "", StringComparison.Ordinal), "$1=***");
        clean = Address().Replace(clean, "$1***");
        clean = Email().Replace(clean, "***");
        clean = Quoted().Replace(clean, "'***'");
        clean = Value().Replace(clean, "=(***)");
        clean = Network().Replace(clean, "***");
        clean = Token().Replace(clean, "***");
        return Cut(clean, MessageMaxLength);
    }

    /// <summary>The exception and those inside it: type, cleaned message, calls.</summary>
    public static string Detail(Exception? exception)
    {
        var text = new StringBuilder();
        for (var error = exception; error is not null && text.Length < DetailMaxLength; error = error.InnerException)
        {
            text.Append(error.GetType().FullName).Append(": ").AppendLine(Text(error.Message)).AppendLine(Calls(error));
        }

        return Cut(text.ToString().TrimEnd(), DetailMaxLength);
    }

    /// <summary>The first call of Linkivi's own code, which tells two faults of a same type apart.</summary>
    public static string? Place(Exception? exception) =>
        exception is null ? null : Calls(exception).Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Contains("Linkivi.", StringComparison.Ordinal));

    /// <summary>The stack without the folders of the machine that built it.</summary>
    private static string Calls(Exception error) => Folder().Replace(error.StackTrace ?? "", " in $1");

    private static string Cut(string text, int length) => text.Length <= length ? text : text[..(char.IsHighSurrogate(text[length - 2]) ? length - 2 : length - 1)] + "…";

    [GeneratedRegex(@"\b([\w-]*(?:password|passwd|pwd|secret|token|key|authorization|signature|cookie)[\w-]*)\s*[=:]\s*(?:""[^""\r\n]*""|(?<!\w)'[^\r\n]*?'(?!\w)|(?:bearer|basic)\s+\S+|[^\s;,&]+)", RegexOptions.IgnoreCase)]
    private static partial Regex Secret();

    [GeneratedRegex(@"\b([a-z][a-z0-9+.-]*://)[^\s'""»)]+", RegexOptions.IgnoreCase)]
    private static partial Regex Address();

    [GeneratedRegex(@"[^\s<>""'(),;:]+@[^\s<>""'(),;:]+")]
    private static partial Regex Email();

    [GeneratedRegex(@"(?<!\w)'[^\r\n]*?'(?!\w)|""[^""\r\n]*""|«[^»\r\n]*»|“[^”\r\n]*”|`[^`\r\n]*`")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"=\s*\([^)\r\n]*\)")]
    private static partial Regex Value();

    [GeneratedRegex(@"\b\d{1,3}(\.\d{1,3}){3}(:\d+)?\b|(?<![\w/])/(?:[\w.-]+/)+[\w.-]*")]
    private static partial Regex Network();

    [GeneratedRegex(@"\b(?=[A-Za-z0-9_-]*\d)[A-Za-z0-9_-]{16,}\b")]
    private static partial Regex Token();

    [GeneratedRegex(@" in \S*?((?:src/|/_/)?[\w.]+\.(?:cs|razor):line \d+)")]
    private static partial Regex Folder();
}
