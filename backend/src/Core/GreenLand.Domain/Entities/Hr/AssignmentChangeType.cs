namespace GreenLand.Domain.Entities.Hr;

/// <summary>Why an <see cref="EmploymentAssignment"/> period changed -- the 8 transfer natures spec §78
/// lists plus <see cref="Promotion"/> (spec §77), so both <c>TransferEmployeeCommand</c> and
/// <c>PromoteEmployeeCommand</c> tag the same ledger with a real reason instead of the free-text
/// <see cref="EmploymentAssignment.ChangeReason"/> alone. Null on the row a hire opens (not a
/// transfer/promotion at all) and remains optional on a transfer for backward compatibility with callers
/// that don't classify it.</summary>
public enum AssignmentChangeType
{
    Promotion,
    DepartmentTransfer,
    FacilityTransfer,
    UnitTransfer,
    LocationTransfer,
    TemporaryAssignment,
    Secondment,
    ActingAssignment,
    FunctionalTransfer
}
