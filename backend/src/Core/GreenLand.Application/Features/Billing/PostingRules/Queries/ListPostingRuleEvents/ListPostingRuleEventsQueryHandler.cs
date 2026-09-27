using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PostingRules.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.PostingRules.Queries.ListPostingRuleEvents;

public sealed class ListPostingRuleEventsQueryHandler : IRequestHandler<ListPostingRuleEventsQuery, Result<IReadOnlyList<PostingRuleEventDto>>>
{
    private static readonly IReadOnlyDictionary<string, string> Descriptions = new Dictionary<string, string>
    {
        [PostingRuleEvents.SalesInvoicePosted] = "Sales invoice created -- Debit is the customer receivable account, Credit is the sales revenue account.",
        [PostingRuleEvents.PurchaseInvoicePosted] = "Purchase invoice created -- Debit is the expense account, Credit is the supplier payable account.",
        [PostingRuleEvents.LandedCostPosted] = "Landed cost posted -- Debit is the default expense account for charges classified as Expense, Credit is the accrual for charges billed by a third party (freight forwarder, customs broker, insurer).",
        [PostingRuleEvents.ExchangeDifferenceRealized] = "Realized exchange difference -- when a foreign-currency invoice is paid at a rate different from the one it was booked at, Debit is the exchange loss account and Credit the exchange gain account.",
        [PostingRuleEvents.IntercompanyTransactionPosted] = "Intercompany transaction -- Debit is the Due From (intercompany receivable) account, Credit is the Due To (intercompany payable) account; each company books its own side, tagged with the other as trading partner.",
        [PostingRuleEvents.SalesDiscountGranted] = "Sales discount -- when set, Debit is the sales discount account: sales invoices credit revenue at the undiscounted price and debit the discounts given here, instead of crediting revenue net.",
        [PostingRuleEvents.CashRoundingDifference] = "Cash rounding -- when a cash payment is rounded to the smallest coin in use, Debit is the account a shortfall is charged to and Credit the one an excess is taken to.",
    };

    public Task<Result<IReadOnlyList<PostingRuleEventDto>>> Handle(ListPostingRuleEventsQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success<IReadOnlyList<PostingRuleEventDto>>(
            PostingRuleEvents.All.Select(e => new PostingRuleEventDto(e, Descriptions[e])).ToList()));
}
