using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>An asset issued to an employee (spec §95): laptop, badge, vehicle, etc. Issued -> Returned, one-way -- a returned asset is reissued as a brand-new record, not reopened.</summary>
public sealed class EmployeeAsset : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public AssetType AssetType { get; private set; }

    public string? AssetName { get; private set; }

    public string? SerialNumber { get; private set; }

    public DateOnly IssueDate { get; private set; }

    public AssetCondition Condition { get; private set; }

    public DateOnly? ReturnDueDate { get; private set; }

    public EmployeeAssetStatus Status { get; private set; }

    public DateOnly? ReturnDate { get; private set; }

    public AssetCondition? ReturnCondition { get; private set; }

    public string? Notes { get; private set; }

    private EmployeeAsset()
    {
    }

    public static EmployeeAsset Create(
        Guid employeeId,
        AssetType assetType,
        DateOnly issueDate,
        AssetCondition condition,
        string? assetName = null,
        string? serialNumber = null,
        DateOnly? returnDueDate = null,
        string? notes = null)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (returnDueDate is not null && returnDueDate < issueDate)
            throw new ArgumentException("Return due date cannot be before the issue date.", nameof(returnDueDate));

        return new EmployeeAsset
        {
            EmployeeId = employeeId,
            AssetType = assetType,
            AssetName = string.IsNullOrWhiteSpace(assetName) ? null : assetName.Trim(),
            SerialNumber = string.IsNullOrWhiteSpace(serialNumber) ? null : serialNumber.Trim(),
            IssueDate = issueDate,
            Condition = condition,
            ReturnDueDate = returnDueDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = EmployeeAssetStatus.Issued
        };
    }

    public void RecordReturn(DateOnly returnDate, AssetCondition returnCondition, string? notes)
    {
        if (Status != EmployeeAssetStatus.Issued)
            throw new InvalidOperationException("Only an issued asset can be recorded as returned.");

        if (returnDate < IssueDate)
            throw new ArgumentException("Return date cannot be before the issue date.", nameof(returnDate));

        ReturnDate = returnDate;
        ReturnCondition = returnCondition;
        Status = EmployeeAssetStatus.Returned;

        if (!string.IsNullOrWhiteSpace(notes))
            Notes = notes.Trim();
    }
}
