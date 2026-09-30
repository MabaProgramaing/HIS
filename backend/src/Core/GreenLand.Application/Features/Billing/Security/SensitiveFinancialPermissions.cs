namespace GreenLand.Application.Features.Billing.Security;

/// <summary>
/// Spec §59-61, §199: figures that are commercially sensitive are granted separately from the screens that show
/// them, so a user can work a report without seeing, say, the margin or the bank balance on it. A query that holds
/// one of these figures returns it as null to a caller without the grant rather than refusing the whole request.
///
/// <para>Already separately grantable before this and reused as they are: Change Exchange Rate
/// (<c>billing:exchange-rates:write</c>), Reopen Fiscal Period (<c>billing:fiscal-periods:reopen</c>, and
/// <c>billing:fiscal-years:reopen</c> for a year), inventory valuation (<c>inventory:cost:view</c>), and Adjust
/// Inventory Cost -- the only paths that change stock cost are posting a landed cost
/// (<c>billing:landed-costs:post</c>) and authorizing an inventory adjustment (<c>inventory:adjustments:authorize</c>).</para>
/// </summary>
public static class SensitiveFinancialPermissions
{
    /// <summary>Cost of sales and the ratios computed from it.</summary>
    public const string ViewCost = "billing:cost:view";

    /// <summary>Gross profit and gross margin.</summary>
    public const string ViewMargin = "billing:margin:view";

    public const string ViewNetProfit = "billing:net-profit:view";

    /// <summary>Cash and bank balances, and the positions derived from them.</summary>
    public const string ViewBankBalance = "billing:bank-balance:view";

    /// <summary>Downloading billing data as a file (spec §199): seeing a report is not the right to take it away.</summary>
    public const string ExportFinancialData = "billing:reports:export";
}
