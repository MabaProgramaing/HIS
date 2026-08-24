using FluentValidation;

namespace GreenLand.Application.Features.Hr.OnCall.Queries.ListOnCallAssignments;

public sealed class ListOnCallAssignmentsQueryValidator : AbstractValidator<ListOnCallAssignmentsQuery>
{
    public ListOnCallAssignmentsQueryValidator()
    {
        RuleFor(x => x.DateTo).GreaterThanOrEqualTo(x => x.DateFrom);
    }
}
