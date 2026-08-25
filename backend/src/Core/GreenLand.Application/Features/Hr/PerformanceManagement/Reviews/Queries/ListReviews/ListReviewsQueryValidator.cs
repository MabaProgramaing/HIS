using FluentValidation;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Queries.ListReviews;

public sealed class ListReviewsQueryValidator : AbstractValidator<ListReviewsQuery>
{
    public ListReviewsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
