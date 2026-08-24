using FluentValidation;

namespace GreenLand.Application.Features.Hr.Benefits.Queries.ListBenefitEnrollments;

public sealed class ListBenefitEnrollmentsQueryValidator : AbstractValidator<ListBenefitEnrollmentsQuery>
{
    public ListBenefitEnrollmentsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
