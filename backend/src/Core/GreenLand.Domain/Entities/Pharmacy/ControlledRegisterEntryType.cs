namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A custody event in the controlled-drug register (spec §22). Every type carries a sign: what
/// increases the pharmacy's holding and what decreases it. There is no "correction" type -- a
/// mistake is fixed with a <see cref="ReversalAdjustment"/> that points at the entry it reverses,
/// because a finalized controlled-drug transaction is never silently edited.
/// </summary>
public enum ControlledRegisterEntryType
{
    OpeningBalance = 1,
    Receipt = 2,
    IssueToPatient = 3,
    IssueToWard = 4,
    ReturnReceived = 5,
    Waste = 6,
    Destruction = 7,
    TransferOut = 8,
    TransferIn = 9,
    ReversalAdjustment = 10,
    CountAdjustment = 11,
}

public static class ControlledRegisterEntryTypeExtensions
{
    /// <summary>True when the type adds to the pharmacy's custody balance.</summary>
    public static bool IsInbound(this ControlledRegisterEntryType type) => type is
        ControlledRegisterEntryType.OpeningBalance
        or ControlledRegisterEntryType.Receipt
        or ControlledRegisterEntryType.ReturnReceived
        or ControlledRegisterEntryType.TransferIn;

    /// <summary>
    /// True when the event legally requires a second person present (spec §22). Waste and
    /// destruction always do; so does a count adjustment, because that is the one entry a single
    /// person could otherwise use to make a shortfall disappear.
    /// </summary>
    public static bool RequiresWitness(this ControlledRegisterEntryType type) => type is
        ControlledRegisterEntryType.Waste
        or ControlledRegisterEntryType.Destruction
        or ControlledRegisterEntryType.CountAdjustment
        or ControlledRegisterEntryType.ReversalAdjustment;
}
