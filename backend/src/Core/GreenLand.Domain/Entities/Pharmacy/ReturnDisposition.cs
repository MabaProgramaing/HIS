namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// What happens to medication that comes back (spec §28). The choice is a clinical/quality decision,
/// not a formality: only <see cref="Restock"/> puts the quantity back into available stock, and it is
/// refused for anything whose integrity or storage history cannot be vouched for.
/// </summary>
public enum ReturnDisposition
{
    Restock = 1,
    Waste = 2,
    Quarantine = 3,
}
