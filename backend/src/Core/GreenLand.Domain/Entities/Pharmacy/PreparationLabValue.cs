using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One laboratory value the preparation was dosed against (spec §35 "patient parameters such as
/// weight/BSA/labs are imported with timestamps").
///
/// The value is snapshotted rather than read live, because what matters afterwards is the number the
/// pharmacist actually saw. <see cref="LaboratoryResultId"/> keeps the link back to the chart so the
/// snapshot can always be traced to its source.
/// </summary>
public sealed class PreparationLabValue : AuditableEntity
{
    public Guid PreparationClinicalContextId { get; private set; }

    /// <summary>The chart result this was imported from, when it was imported rather than entered.</summary>
    public Guid? LaboratoryResultId { get; private set; }

    public Guid? LabTestDefinitionId { get; private set; }

    /// <summary>The test name as it stood when imported -- definitions get renamed, this record must not.</summary>
    public string TestName { get; private set; } = null!;

    public decimal? NumericValue { get; private set; }

    public string? TextValue { get; private set; }

    public string? Unit { get; private set; }

    public DateTimeOffset? ObservedAt { get; private set; }

    public bool IsAbnormal { get; private set; }

    private PreparationLabValue()
    {
    }

    public static PreparationLabValue Create(
        Guid preparationClinicalContextId,
        string testName,
        decimal? numericValue,
        string? textValue,
        string? unit,
        DateTimeOffset? observedAt,
        bool isAbnormal = false,
        Guid? laboratoryResultId = null,
        Guid? labTestDefinitionId = null)
    {
        if (preparationClinicalContextId == Guid.Empty)
            throw new ArgumentException("A clinical context is required.", nameof(preparationClinicalContextId));

        if (string.IsNullOrWhiteSpace(testName))
            throw new ArgumentException("A test name is required.", nameof(testName));

        if (numericValue is null && string.IsNullOrWhiteSpace(textValue))
            throw new ArgumentException("A lab value must carry a result.", nameof(numericValue));

        return new PreparationLabValue
        {
            PreparationClinicalContextId = preparationClinicalContextId,
            LaboratoryResultId = laboratoryResultId,
            LabTestDefinitionId = labTestDefinitionId,
            TestName = testName.Trim(),
            NumericValue = numericValue,
            TextValue = string.IsNullOrWhiteSpace(textValue) ? null : textValue.Trim(),
            Unit = string.IsNullOrWhiteSpace(unit) ? null : unit.Trim(),
            ObservedAt = observedAt,
            IsAbnormal = isAbnormal,
        };
    }
}
