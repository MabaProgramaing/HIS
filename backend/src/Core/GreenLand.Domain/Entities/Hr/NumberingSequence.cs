using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §129 "Numbering Sequences" -- a per-facility (or company-wide, when <see cref="FacilityId"/>
/// is null, matching <see cref="PayrollComponent"/>/<see cref="LeavePolicy"/>/<see cref="PublicHoliday"/>'s own
/// nullable-FacilityId convention) auto-numbering generator for <see cref="Employee.EmployeeNumber"/>,
/// <see cref="RecruitmentRequisition.RequisitionNumber"/>, and <see cref="PayrollBankBatch.BatchNumber"/>.
/// Concurrency safety for "two simultaneous callers must never get the same number" relies on this entity's
/// own <see cref="AuditableEntity.RowVersion"/> optimistic-concurrency token plus the unique index each of
/// those three number columns already carries -- the same DB-level guarantee this codebase already leans on
/// elsewhere (e.g. <see cref="PayrollBankBatch.BatchNumber"/>'s own uniqueness check) rather than a bespoke
/// distributed lock.</summary>
public sealed class NumberingSequence : AuditableEntity
{
    public Guid? FacilityId { get; private set; }

    public NumberingSequenceType SequenceType { get; private set; }

    public string Prefix { get; private set; } = null!;

    public int NextValue { get; private set; }

    public int Padding { get; private set; }

    public bool IsActive { get; private set; }

    private NumberingSequence()
    {
    }

    public static NumberingSequence Create(
        Guid? facilityId, NumberingSequenceType sequenceType, string prefix, int padding, int startingValue = 1)
    {
        if (padding is < 0 or > 10)
            throw new ArgumentException("Padding must be between 0 and 10.", nameof(padding));

        if (startingValue < 1)
            throw new ArgumentException("Starting value must be at least 1.", nameof(startingValue));

        return new NumberingSequence
        {
            FacilityId = facilityId,
            SequenceType = sequenceType,
            Prefix = prefix?.Trim() ?? string.Empty,
            NextValue = startingValue,
            Padding = padding,
            IsActive = true
        };
    }

    /// <summary>Atomically (under the caller's own SaveChanges + RowVersion check) formats and consumes the
    /// next number in the sequence.</summary>
    public string GenerateNext()
    {
        var formatted = $"{Prefix}{NextValue.ToString($"D{Padding}")}";
        NextValue++;

        return formatted;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
