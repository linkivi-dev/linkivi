namespace Linkivi.Ui;

/// <summary>How many red lights « État du serveur » has, for the menu of the console (administration.md, rule 28).</summary>
public interface IConsoleProblems
{
    int Count { get; }
}
