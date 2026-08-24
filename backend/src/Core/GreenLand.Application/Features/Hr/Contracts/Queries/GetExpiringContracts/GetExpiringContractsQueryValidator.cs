using FluentValidation;

namespace GreenLand.Application.Features.Hr.Contracts.Queries.GetExpiringContracts;

public sealed class GetExpiringContractsQueryValidator : AbstractValidator<GetExpiringContractsQuery>
{
    public GetExpiringContractsQueryValidator()
    {
        RuleFor(x => x.DaysAhead).GreaterThanOrEqualTo(1).LessThanOrEqualTo(365);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
