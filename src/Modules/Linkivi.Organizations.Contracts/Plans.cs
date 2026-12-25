namespace Linkivi.Organizations.Contracts;

/// <summary>
/// The offer of an organization (spec facturation.md, rule 1; ADR 0033): Free is a trial with every feature; the others have no end.
/// </summary>
public enum Plan
{
    Free,
    Essential,
    Pro,
    OnPremise,
}

public static class PlanFeatures
{
    /// <summary>
    /// Driving the screens from a distance (facturation.md, rule 26): Pro, the trial, which has every feature of Pro, and On premise.
    /// </summary>
    public static bool HasRemoteControl(this Plan plan) => plan is not Plan.Essential;

    /// <summary>Writing and showing one's own web pages (facturation.md, rule 27): Pro, the trial and On premise.</summary>
    public static bool HasHtmlPages(this Plan plan) => plan is not Plan.Essential;
}
