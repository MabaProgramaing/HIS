using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesControls;

/// <summary>One way a document breaks the sales controls. <paramref name="LineNumber"/> is null for the document as a whole.</summary>
public sealed record SalesControlBreachDto(string Code, int? LineNumber, string Message);

public enum SalesControlVerdict
{
    /// <summary>No controls are configured, or the document breaks none.</summary>
    Clean = 1,

    /// <summary>It breaks some, but the policy only warns.</summary>
    Warn = 2,

    /// <summary>It breaks some, and an approval or override already covers it as it stands.</summary>
    Covered = 3,
    Blocked = 4,
    ApprovalRequired = 5,
    ApprovalPending = 6,
}

/// <param name="NetSales">Base-currency net of the lines whose cost is known -- what the margin is measured on.</param>
/// <param name="Cost">Their cost at the current average unit cost.</param>
/// <param name="MarginPercent">Null when no line has a known cost.</param>
public sealed record SalesControlCheckDto(
    IReadOnlyList<SalesControlBreachDto> Breaches,
    SalesControlVerdict Verdict,
    bool CanOverride,
    decimal NetSales,
    decimal Cost,
    decimal? MarginPercent);

/// <summary>A sales document as the controls see it; <see cref="ExchangeRate"/> brings its prices into the base currency.</summary>
public sealed record SalesControlDocument(
    SalesControlDocumentType Type, Guid Id, string Number, Guid CustomerId, decimal Amount, decimal ExchangeRate, IReadOnlyList<PricedSalesLine> Lines);

/// <summary>
/// The Sales Controls engine (spec §124-125): minimum price, maximum discount (any, and hand-entered), minimum gross margin,
/// loss-making sales and restricted items. Margin is measured on the lines whose cost Inventory knows -- a service line
/// has no stock cost, so it neither props up nor drags down the margin. Checked where credit is: sales orders at submission
/// and confirmation, invoices at posting. Handlers build one per request, like <c>CreditControl</c>.
/// </summary>
public sealed class SalesControlEngine(IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
{
    public const string OverridePermission = "billing:sales-control:override";

    public async Task<SalesControlCheckDto> CheckAsync(SalesControlDocument document, CancellationToken cancellationToken)
    {
        var canOverride = currentUser.HasPermission(OverridePermission);
        var policy = await dbContext.SalesControlPolicies.AsNoTracking().FirstOrDefaultAsync(cancellationToken);

        var itemIds = document.Lines.Where(l => l.ItemId is not null).Select(l => l.ItemId!.Value).Distinct().ToList();
        var itemControls = await dbContext.ItemSalesControls.AsNoTracking()
            .Where(c => itemIds.Contains(c.ItemId))
            .ToDictionaryAsync(c => c.ItemId, cancellationToken);
        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);
        var unitCosts = await UnitCostsAsync(itemIds, cancellationToken);

        var breaches = new List<SalesControlBreachDto>();
        decimal netSales = 0m, cost = 0m;

        foreach (var line in document.Lines.OrderBy(l => l.LineNumber))
        {
            var label = line.ItemId is { } id ? items.GetValueOrDefault(id, "item") : line.Description ?? "service";

            if (line.ItemId is { } itemId && itemControls.TryGetValue(itemId, out var control))
            {
                if (control.IsRestricted)
                    breaches.Add(new("RESTRICTED", line.LineNumber, $"Line {line.LineNumber} sells {label}, a restricted item."));

                var basePrice = Math.Round(line.UnitPrice * document.ExchangeRate, 4, MidpointRounding.AwayFromZero);

                if (control.MinimumPrice is { } floor && basePrice < floor)
                    breaches.Add(new("MIN_PRICE", line.LineNumber, $"Line {line.LineNumber} sells {label} at {basePrice:N2}, below its minimum price of {floor:N2}."));
            }

            if (policy is not null && line.GrossAmount > 0)
            {
                var discountPercent = line.DiscountAmount / line.GrossAmount * 100m;
                var manual = (line.LineDiscountRuleId is null ? line.LineDiscountAmount : 0m)
                    + (line.InvoiceDiscountRuleId is null ? line.InvoiceDiscountAmount : 0m);
                var manualPercent = manual / line.GrossAmount * 100m;

                if (policy.MaximumDiscountPercent is { } ceiling && discountPercent > ceiling)
                    breaches.Add(new("MAX_DISCOUNT", line.LineNumber, $"Line {line.LineNumber} is discounted {discountPercent:N2}%, above the {ceiling:N2}% ceiling."));

                if (policy.ManualDiscountApprovalPercent is { } manualCeiling && manualPercent > manualCeiling)
                    breaches.Add(new("MANUAL_DISCOUNT", line.LineNumber, $"Line {line.LineNumber} carries a {manualPercent:N2}% discount entered by hand, above the {manualCeiling:N2}% that needs approval."));
            }

            if (line.ItemId is { } costedItem && unitCosts.TryGetValue(costedItem, out var unitCost))
            {
                netSales += line.NetAmount * document.ExchangeRate;
                cost += line.Quantity * unitCost;
            }
        }

        netSales = Math.Round(netSales, 4, MidpointRounding.AwayFromZero);
        cost = Math.Round(cost, 4, MidpointRounding.AwayFromZero);
        decimal? margin = netSales > 0 ? Math.Round((netSales - cost) / netSales * 100m, 2, MidpointRounding.AwayFromZero) : null;

        if (policy is not null && (netSales > 0 || cost > 0))
        {
            if (policy.FlagLossMakingSales && netSales < cost)
                breaches.Add(new("LOSS", null, $"{document.Number} sells stock for {netSales:N2} that costs {cost:N2} -- a loss of {cost - netSales:N2}."));
            else if (policy.MinimumMarginPercent is { } marginFloor && margin is { } m && m < marginFloor)
                breaches.Add(new("MIN_MARGIN", null, $"{document.Number}'s gross margin is {m:N2}%, below the {marginFloor:N2}% floor."));
        }

        if (breaches.Count == 0)
            return new SalesControlCheckDto(breaches, SalesControlVerdict.Clean, canOverride, netSales, cost, margin);

        // Restricted items and minimum prices are breaches even without a policy row; the action then defaults to approval.
        var action = policy?.Action ?? SalesControlAction.RequireApproval;

        if (action == SalesControlAction.Warn)
            return new SalesControlCheckDto(breaches, SalesControlVerdict.Warn, canOverride, netSales, cost, margin);

        var signature = Signature(breaches);
        var approvals = await dbContext.SalesControlApprovals.AsNoTracking()
            .Where(a => a.DocumentType == document.Type && a.DocumentId == document.Id)
            .ToListAsync(cancellationToken);

        var verdict = approvals.Any(a => a.Covers(signature)) ? SalesControlVerdict.Covered
            : action == SalesControlAction.Block ? SalesControlVerdict.Blocked
            : approvals.Any(a => a.Status == SalesControlApprovalStatus.Pending && a.BreachSignature == signature) ? SalesControlVerdict.ApprovalPending
            : SalesControlVerdict.ApprovalRequired;

        return new SalesControlCheckDto(breaches, verdict, canOverride, netSales, cost, margin);
    }

    /// <summary>
    /// Lets the document through or says why not. <paramref name="overrideControls"/> is the caller asking to use the
    /// override permission; when used, an <see cref="SalesControlApprovalStatus.Overridden"/> record is added for the
    /// caller's own save, so every breach that got through is on file with who allowed it.
    /// </summary>
    public async Task<Result> EnforceAsync(SalesControlDocument document, bool overrideControls, string errorPrefix, CancellationToken cancellationToken)
    {
        var check = await CheckAsync(document, cancellationToken);

        if (check.Verdict is SalesControlVerdict.Clean or SalesControlVerdict.Warn or SalesControlVerdict.Covered)
            return Result.Success();

        if (overrideControls)
        {
            if (!check.CanOverride)
                return Result.Failure(Error.Forbidden($"{errorPrefix}.SalesControlOverrideForbidden", "You do not hold the permission to override the sales controls."));

            dbContext.SalesControlApprovals.Add(SalesControlApproval.Override(
                document.Type, document.Id, document.Number, document.CustomerId, document.Amount,
                Describe(check.Breaches), Signature(check.Breaches), currentUser.UserId, clock.UtcNow));

            return Result.Success();
        }

        var detail = Describe(check.Breaches);

        return check.Verdict switch
        {
            SalesControlVerdict.ApprovalPending => Result.Failure(Error.Validation(
                $"{errorPrefix}.SalesControlApprovalPending", $"{detail} Its sales control approval is still waiting on the approval workflow.")),
            SalesControlVerdict.ApprovalRequired => Result.Failure(Error.Validation(
                $"{errorPrefix}.SalesControlApprovalRequired", $"{detail} Request a sales control approval before continuing.")),
            _ => Result.Failure(Error.Validation($"{errorPrefix}.SalesControlBreached", detail)),
        };
    }

    public static string Describe(IReadOnlyList<SalesControlBreachDto> breaches) => string.Join(" ", breaches.Select(b => b.Message));

    /// <summary>The breaches with the figures that make them, hashed: any change to what the approver saw changes it.</summary>
    public static string Signature(IReadOnlyList<SalesControlBreachDto> breaches)
    {
        var canonical = string.Join("|", breaches
            .OrderBy(b => b.Code, StringComparer.Ordinal).ThenBy(b => b.LineNumber ?? 0)
            .Select(b => string.Create(CultureInfo.InvariantCulture, $"{b.Code}:{b.LineNumber}:{b.Message}")));

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    /// <summary>Current average unit cost per item across warehouses, weighted by what each holds; an item with nothing on
    /// hand falls back to the plain average of its warehouses' costs, and one never costed has no entry.</summary>
    private async Task<Dictionary<Guid, decimal>> UnitCostsAsync(IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken)
    {
        if (itemIds.Count == 0)
            return [];

        var states = await dbContext.ItemCostStates.AsNoTracking()
            .Where(s => itemIds.Contains(s.ItemId))
            .Select(s => new { s.ItemId, s.QuantityOnHand, s.TotalValue, s.AverageUnitCost })
            .ToListAsync(cancellationToken);

        return states.GroupBy(s => s.ItemId).ToDictionary(g => g.Key, g =>
        {
            var quantity = g.Sum(s => s.QuantityOnHand);
            return quantity > 0 ? g.Sum(s => s.TotalValue) / quantity : g.Average(s => s.AverageUnitCost);
        });
    }
}
