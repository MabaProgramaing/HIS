using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

public enum BillableServiceCategory
{
    Consultation,
    Procedure,
    Laboratory,
    Imaging,
    Nursing,
    Room,
    Other,
}

/// <summary>
/// One line of the hospital's service price list (the charge master): what a patient can be charged for,
/// at what price in the base currency, and -- for a <see cref="BillableServiceCategory.Consultation"/>
/// tied to a department -- the fee charged automatically when a visit to that department opens.
/// </summary>
public sealed class BillableService : AuditableEntity
{
    public const int MaxCodeLength = 40;
    public const int MaxNameLength = 200;

    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public BillableServiceCategory Category { get; private set; }

    /// <summary>Unit price in the base currency.</summary>
    public decimal Price { get; private set; }

    /// <summary>The department ("department" catalog) whose visits carry this consultation fee.</summary>
    public Guid? DepartmentItemId { get; private set; }

    /// <summary>Revenue account for the invoice line; null uses the invoice's (posting rule's).</summary>
    public Guid? RevenueAccountId { get; private set; }

    public bool IsActive { get; private set; } = true;

    private BillableService()
    {
    }

    public static BillableService Create(
        string code, string nameEn, string? nameAr, BillableServiceCategory category, decimal price,
        Guid? departmentItemId = null, Guid? revenueAccountId = null)
    {
        var service = new BillableService { Code = Required(code, MaxCodeLength, nameof(code)).ToUpperInvariant() };
        service.Update(nameEn, nameAr, category, price, departmentItemId, revenueAccountId);
        return service;
    }

    public void Update(
        string nameEn, string? nameAr, BillableServiceCategory category, decimal price, Guid? departmentItemId, Guid? revenueAccountId)
    {
        if (price < 0)
            throw new ArgumentOutOfRangeException(nameof(price), "A price cannot be negative.");

        if (departmentItemId is not null && category != BillableServiceCategory.Consultation)
            throw new ArgumentException("Only a consultation fee is tied to a department.", nameof(departmentItemId));

        NameEn = Required(nameEn, MaxNameLength, nameof(nameEn));
        NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : Required(nameAr, MaxNameLength, nameof(nameAr));
        Category = category;
        Price = decimal.Round(price, 2);
        DepartmentItemId = departmentItemId;
        RevenueAccountId = revenueAccountId;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    private static string Required(string value, int max, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A value is required.", name);

        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : throw new ArgumentException($"At most {max} characters.", name);
    }
}
