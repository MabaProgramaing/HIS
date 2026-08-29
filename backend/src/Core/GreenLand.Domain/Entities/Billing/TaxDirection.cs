namespace GreenLand.Domain.Entities.Billing;

/// <summary>Which side of the VAT relationship a <see cref="TaxTransaction"/> sits on (spec §39's
/// "Input Tax"/"Output Tax") -- <see cref="Output"/> is tax collected on a sale, owed to the tax
/// authority (a liability); <see cref="Input"/> is tax paid on a purchase, reclaimable from the tax
/// authority (an asset). <c>GetTaxSummaryQueryHandler</c>'s Net Tax Payable is Output minus Input.
public enum TaxDirection
{
    Output,
    Input
}
