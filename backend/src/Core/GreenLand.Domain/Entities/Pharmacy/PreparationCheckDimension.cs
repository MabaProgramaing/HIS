namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The things a second pharmacist confirms independently before a hazardous preparation is released
/// (spec §35). Fixed rather than configurable: these six are the ones the requirement names, and a
/// site that could switch one off would be turning off the control itself.
/// </summary>
public enum PreparationCheckDimension
{
    Drug = 1,
    Dose = 2,
    Patient = 3,
    Diluent = 4,
    Concentration = 5,
    CalculatedVolume = 6,
}

public static class PreparationCheckDimensions
{
    /// <summary>Every dimension the independent double check has to cover.</summary>
    public static readonly IReadOnlyList<PreparationCheckDimension> All =
    [
        PreparationCheckDimension.Drug,
        PreparationCheckDimension.Dose,
        PreparationCheckDimension.Patient,
        PreparationCheckDimension.Diluent,
        PreparationCheckDimension.Concentration,
        PreparationCheckDimension.CalculatedVolume,
    ];
}
