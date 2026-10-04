using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices;

public enum PurchaseMatchOutcome
{
    /// <summary>Not linked to a goods receipt (a service or expense purchase): there is nothing to match against.</summary>
    NotApplicable = 1,

    /// <summary>Agrees with what was ordered, accepted and invoiced, within the reference's own tolerances.</summary>
    Clean = 2,

    /// <summary>Does not agree, and nobody has accepted that: the invoice may not post.</summary>
    Variance = 3,

    /// <summary>Does not agree, but a person with the authority reviewed it and accepted it, with a reason.</summary>
    Overridden = 4,
}

/// <summary>What a goods receipt took in of one item: the quantity and the supplier's unit cost it was received at.</summary>
public sealed record PurchaseMatchReceiptLine(Guid ItemId, decimal Quantity, decimal? UnitCost);

public sealed record PurchaseMatchAssessment(PurchaseMatchOutcome Outcome, IReadOnlyList<string> Problems)
{
    public string? Detail => Problems.Count == 0 ? null : string.Join(" ", Problems);

    /// <summary>Whether the invoice is free to post as far as the three-way match is concerned.</summary>
    public bool MayPost => Outcome is not PurchaseMatchOutcome.Variance;
}

/// <summary>
/// Spec §21 3-Way Matching: what was ordered, what was received, what the supplier invoiced -- and when
/// they disagree, show the variance, hold the invoice back, allow tolerance, and require approval to
/// proceed. Inventory computes the quantity/price comparison and stores the tolerances on the invoice
/// reference (they are supplier/contract terms); this is the Billing side that acts on it. Also checks the
/// figure Billing itself is about to book against the amount the supplier's invoice was captured at, since
/// nothing else stops a Draft being keyed for a different sum than the invoice it claims to record.
/// </summary>
public static class PurchaseMatchPolicy
{
    /// <summary>
    /// With <paramref name="receiptLines"/> (the linked receipt's lines, see <see cref="ReceiptLinesAsync"/>) the match
    /// also goes line by line: each item's invoiced quantity against what that receipt took in of it, and each invoice
    /// line's net unit price against the unit cost it was received at -- so two lines that are wrong in opposite
    /// directions cannot cancel out in the totals. Needs the invoice's lines loaded.
    /// </summary>
    public static PurchaseMatchAssessment Evaluate(
        PurchaseInvoice invoice, PurchaseInvoiceReference? reference, IReadOnlyList<PurchaseMatchReceiptLine>? receiptLines = null)
    {
        if (invoice.PurchaseInvoiceReferenceId is null)
            return new PurchaseMatchAssessment(PurchaseMatchOutcome.NotApplicable, []);

        var problems = new List<string>();

        if (reference is null)
        {
            problems.Add("The linked supplier invoice reference could not be found.");
        }
        else
        {
            switch (reference.MatchStatus)
            {
                case InvoiceMatchStatus.Unmatched:
                    problems.Add("The supplier invoice has not been matched against what was received.");
                    break;
                case InvoiceMatchStatus.VarianceQuantity:
                    problems.Add("The quantity invoiced differs from the quantity accepted, beyond tolerance.");
                    break;
                case InvoiceMatchStatus.VariancePrice:
                    problems.Add("The amount invoiced differs from the value accepted, beyond tolerance.");
                    break;
                case InvoiceMatchStatus.VarianceBoth:
                    problems.Add("Both the quantity and the amount invoiced differ from what was accepted, beyond tolerance.");
                    break;
            }

            // Amounts in different currencies cannot be compared; the reference records the currency it was captured in.
            if (reference.Currency is { } capturedIn && invoice.CurrencyCode is { } invoicedIn && capturedIn != invoicedIn)
            {
                problems.Add($"The supplier invoice was captured in {capturedIn} but this invoice is in {invoicedIn}.");
            }
            // Net of tax: the reference's amount is valued against what was received, which carries no tax.
            else if (!AmountAgrees(invoice.NetTotal, reference.InvoicedAmount, reference.PriceTolerance))
            {
                problems.Add(
                    $"This invoice is for {invoice.NetTotal:0.00} before tax but the supplier invoice was captured at {reference.InvoicedAmount:0.00}.");
            }

            if (receiptLines is not null)
                problems.AddRange(LineProblems(invoice, reference, receiptLines));
        }

        if (problems.Count == 0)
            return new PurchaseMatchAssessment(PurchaseMatchOutcome.Clean, []);

        return new PurchaseMatchAssessment(
            invoice.IsMatchOverridden ? PurchaseMatchOutcome.Overridden : PurchaseMatchOutcome.Variance, problems);
    }

    /// <summary>The lines of the goods receipt a reference invoices; null when the reference covers a whole order
    /// rather than one receipt (there is no single receipt to compare lines against).</summary>
    public static async Task<IReadOnlyList<PurchaseMatchReceiptLine>?> ReceiptLinesAsync(
        IApplicationDbContext dbContext, PurchaseInvoiceReference? reference, CancellationToken cancellationToken)
    {
        if (reference?.GoodsReceiptId is not { } receiptId)
            return null;

        return await dbContext.GoodsReceiptLines.AsNoTracking()
            .Where(l => l.GoodsReceiptId == receiptId)
            .Select(l => new PurchaseMatchReceiptLine(l.ItemId, l.Quantity, l.UnitCost))
            .ToListAsync(cancellationToken);
    }

    private static IEnumerable<string> LineProblems(
        PurchaseInvoice invoice, PurchaseInvoiceReference reference, IReadOnlyList<PurchaseMatchReceiptLine> receiptLines)
    {
        var received = receiptLines.GroupBy(l => l.ItemId).ToDictionary(
            g => g.Key,
            g => (Quantity: g.Sum(l => l.Quantity),
                UnitCost: g.Where(l => l.UnitCost is not null).Sum(l => l.Quantity) is var costed and > 0
                    ? g.Where(l => l.UnitCost is not null).Sum(l => l.Quantity * l.UnitCost!.Value) / costed
                    : (decimal?)null));

        var goodsLines = invoice.Lines.Where(l => l.ItemId is not null).OrderBy(l => l.LineNumber).ToList();

        foreach (var line in goodsLines.Where(l => !received.ContainsKey(l.ItemId!.Value)))
            yield return $"Line {line.LineNumber} bills an item the goods receipt did not take in.";

        foreach (var item in goodsLines.Where(l => received.ContainsKey(l.ItemId!.Value)).GroupBy(l => l.ItemId!.Value))
        {
            var invoiced = item.Sum(l => l.Quantity);
            var (quantity, unitCost) = received[item.Key];

            if (!AmountAgrees(invoiced, quantity, reference.QuantityTolerance))
                yield return $"Line {item.First().LineNumber} bills {invoiced:0.####} but {quantity:0.####} were received.";

            if (unitCost is not { } cost)
                continue;

            foreach (var line in item.Where(l => l.Quantity > 0))
            {
                var unitPrice = line.NetAmount / line.Quantity;

                if (!AmountAgrees(unitPrice, cost, reference.PriceTolerance))
                    yield return $"Line {line.LineNumber} is priced at {unitPrice:0.00##} a unit but was received at {cost:0.00##}.";
            }
        }
    }

    private static bool AmountAgrees(decimal booked, decimal captured, decimal tolerance)
    {
        if (captured == 0m)
            return booked == 0m;

        return Math.Abs(booked - captured) / Math.Abs(captured) <= tolerance;
    }
}
