using FluentValidation;

namespace GreenLand.Application.Features.Hr.StaffingStandards.Queries.ListStaffingStandards;

public sealed class ListStaffingStandardsQueryValidator : AbstractValidator<ListStaffingStandardsQuery>
{
    public ListStaffingStandardsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
