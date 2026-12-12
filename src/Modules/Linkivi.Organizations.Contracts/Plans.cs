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
