using FluentValidation;

namespace GreenLand.Application.Features.Hr.PromotionsTransfers.Queries.ListPromotionHistory;

public sealed class ListPromotionHistoryQueryValidator : AbstractValidator<ListPromotionHistoryQuery>
{
    public ListPromotionHistoryQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
