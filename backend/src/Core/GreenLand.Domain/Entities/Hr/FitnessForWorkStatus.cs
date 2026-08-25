namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §82's own deliberately minimal HR-facing field: "Fit for Work = Yes / No / Restricted".</summary>
public enum FitnessForWorkStatus
{
    Fit,
    Unfit,
    Restricted
}
