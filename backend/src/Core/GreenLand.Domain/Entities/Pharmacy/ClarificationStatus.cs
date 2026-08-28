namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>Lifecycle of a question put to the prescriber (spec §16).</summary>
public enum ClarificationStatus
{
    Open = 1,
    Answered = 2,
    Withdrawn = 3,
}
