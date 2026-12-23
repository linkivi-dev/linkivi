namespace Linkivi.Ui;

/// <summary>A red light of « État du serveur », in the reader's language, and the page that repairs it.</summary>
public sealed record ServerProblem(string Text, string Link);

/// <summary>The red lights of the server, for the home page of the console (administration.md, rule 40).</summary>
public interface IServerProblems
{
    /// <summary>The worst first; null while nothing was checked lately.</summary>
    IReadOnlyList<ServerProblem>? Read();
}
