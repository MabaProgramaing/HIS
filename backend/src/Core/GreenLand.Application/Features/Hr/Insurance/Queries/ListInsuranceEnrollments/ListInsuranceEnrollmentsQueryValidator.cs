using FluentValidation;

namespace GreenLand.Application.Features.Hr.Insurance.Queries.ListInsuranceEnrollments;

public sealed class ListInsuranceEnrollmentsQueryValidator : AbstractValidator<ListInsuranceEnrollmentsQuery>
{
    public ListInsuranceEnrollmentsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
