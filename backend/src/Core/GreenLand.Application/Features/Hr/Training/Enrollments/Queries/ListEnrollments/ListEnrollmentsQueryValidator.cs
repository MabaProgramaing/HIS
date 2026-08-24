using FluentValidation;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Queries.ListEnrollments;

public sealed class ListEnrollmentsQueryValidator : AbstractValidator<ListEnrollmentsQuery>
{
    public ListEnrollmentsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
