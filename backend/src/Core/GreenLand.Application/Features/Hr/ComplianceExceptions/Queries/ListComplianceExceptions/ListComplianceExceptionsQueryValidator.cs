using FluentValidation;

namespace GreenLand.Application.Features.Hr.ComplianceExceptions.Queries.ListComplianceExceptions;

public sealed class ListComplianceExceptionsQueryValidator : AbstractValidator<ListComplianceExceptionsQuery>
{
    public ListComplianceExceptionsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
