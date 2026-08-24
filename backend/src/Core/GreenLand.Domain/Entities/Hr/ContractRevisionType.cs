namespace GreenLand.Domain.Entities.Hr;

/// <summary>Why a new <see cref="EmploymentContract"/> version was drafted against a prior one (spec §19).</summary>
public enum ContractRevisionType
{
    Renewal,
    Amendment,
    Replacement
}
