using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Every label that came off a printer (spec §26): which template, for which dispense line, by whom,
/// and — when it was a reprint of something that matters — why.
///
/// The reason a reprint is worth recording at all: a second label for a controlled dose is a second
/// object in the world that says "this is that drug for that patient". If one goes missing and
/// nobody knows a second existed, the count that follows is unanswerable.
/// </summary>
public sealed class LabelPrintRecord : AuditableEntity
{
    public Guid PharmacyLabelTemplateId { get; private set; }

    public PharmacyLabelClass LabelClass { get; private set; }

    public Guid DispenseId { get; private set; }

    /// <summary>Null when the whole dispense was printed as a sheet rather than a single line.</summary>
    public Guid? DispenseLineId { get; private set; }

    public Guid PharmacyLocationId { get; private set; }

    public int Copies { get; private set; }

    public bool IsReprint { get; private set; }

    /// <summary>Structured reason, required for a reprint of a controlled or high-alert label.</summary>
    public Guid? ReprintReasonItemId { get; private set; }

    /// <summary>Free text beside the coded reason -- what happened, not what was decided.</summary>
    public string? ReprintComment { get; private set; }

    public Guid PrintedByUserId { get; private set; }

    public DateTimeOffset PrintedAt { get; private set; }

    private LabelPrintRecord()
    {
    }

    public static LabelPrintRecord Record(
        Guid pharmacyLabelTemplateId,
        PharmacyLabelClass labelClass,
        Guid dispenseId,
        Guid? dispenseLineId,
        Guid pharmacyLocationId,
        int copies,
        bool isReprint,
        bool reasonRequired,
        Guid? reprintReasonItemId,
        string? reprintComment,
        Guid printedByUserId,
        DateTimeOffset printedAt)
    {
        if (pharmacyLabelTemplateId == Guid.Empty)
            throw new ArgumentException("A template is required.", nameof(pharmacyLabelTemplateId));

        if (dispenseId == Guid.Empty)
            throw new ArgumentException("A dispense is required.", nameof(dispenseId));

        if (copies is < 1 or > 20)
            throw new ArgumentOutOfRangeException(nameof(copies), "A print run is between 1 and 20 copies.");

        if (printedByUserId == Guid.Empty)
            throw new ArgumentException("A printing user is required.", nameof(printedByUserId));

        if (isReprint && reasonRequired && reprintReasonItemId is null)
            throw new InvalidOperationException("Reprinting this label needs a coded reason.");

        if (!isReprint && reprintReasonItemId is not null)
            throw new ArgumentException("A first print has no reprint reason.", nameof(reprintReasonItemId));

        return new LabelPrintRecord
        {
            PharmacyLabelTemplateId = pharmacyLabelTemplateId,
            LabelClass = labelClass,
            DispenseId = dispenseId,
            DispenseLineId = dispenseLineId,
            PharmacyLocationId = pharmacyLocationId,
            Copies = copies,
            IsReprint = isReprint,
            ReprintReasonItemId = reprintReasonItemId,
            ReprintComment = string.IsNullOrWhiteSpace(reprintComment) ? null : reprintComment.Trim(),
            PrintedByUserId = printedByUserId,
            PrintedAt = printedAt,
        };
    }
}
