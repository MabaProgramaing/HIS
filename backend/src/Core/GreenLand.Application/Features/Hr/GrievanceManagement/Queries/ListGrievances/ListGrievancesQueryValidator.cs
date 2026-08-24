using FluentValidation;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Queries.ListGrievances;

public sealed class ListGrievancesQueryValidator : AbstractValidator<ListGrievancesQuery>
{
    public ListGrievancesQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
