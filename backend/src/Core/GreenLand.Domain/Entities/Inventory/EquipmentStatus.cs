namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Where a physical device is in its working life, as the people who use and service it would say.
///
/// Deliberately separate from Billing's <c>FixedAssetStatus</c>, which has only Active and Disposed
/// and means something else: a machine in maintenance is still very much an active asset, and
/// conflating the two would make a depreciation run depend on whether a technician had finished a
/// job. The nearest precedent in this codebase is <c>BedStatus</c> — an operational state on a
/// physical thing, owned by the people who move it around rather than by the ledger.
/// </summary>
public enum EquipmentStatus
{
    /// <summary>Available for clinical use.</summary>
    InService = 1,

    /// <summary>Out of use for planned work: preventive maintenance, calibration, inspection.</summary>
    InMaintenance = 2,

    /// <summary>Broken and waiting for a repair that has not started, or waiting for parts.</summary>
    AwaitingRepair = 3,

    /// <summary>Taken out of service for good, still owned and still physically present.</summary>
    Retired = 4,

    /// <summary>Physically destroyed or sent for destruction.</summary>
    Scrapped = 5,

    /// <summary>
    /// Unaccounted for. Distinct from <see cref="Scrapped"/> because an asset nobody can find is an
    /// open question, not a closed one — it may turn up, and until it does it should keep appearing
    /// in whatever list prompts somebody to look for it.
    /// </summary>
    Lost = 6,
}
