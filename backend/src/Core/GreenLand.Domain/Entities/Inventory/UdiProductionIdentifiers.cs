namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// The variable half of a Unique Device Identifier (spec §35): the parts that differ from one unit on
/// the shelf to the next, as opposed to the Device Identifier which names the model.
///
/// Flags rather than a single choice, because a device commonly carries several at once — an implant
/// is labelled with lot, expiry <i>and</i> serial, and they are not alternatives. Which of them an
/// item requires is derived from its tracking flags in <see cref="Item.RequiredProductionIdentifiers"/>
/// rather than stored, so the two cannot contradict each other.
/// </summary>
[Flags]
public enum UdiProductionIdentifiers
{
    None = 0,

    /// <summary>GS1 AI 10 — batch or lot.</summary>
    LotNumber = 1,

    /// <summary>GS1 AI 17 — expiry.</summary>
    ExpiryDate = 2,

    /// <summary>GS1 AI 21 — the unit's own serial number.</summary>
    SerialNumber = 4,
}
