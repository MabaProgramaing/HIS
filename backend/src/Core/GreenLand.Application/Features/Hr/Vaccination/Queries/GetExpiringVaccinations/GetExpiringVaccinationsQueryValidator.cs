using FluentValidation;

namespace GreenLand.Application.Features.Hr.Vaccination.Queries.GetExpiringVaccinations;

public sealed class GetExpiringVaccinationsQueryValidator : AbstractValidator<GetExpiringVaccinationsQuery>
{
    public GetExpiringVaccinationsQueryValidator()
    {
        RuleFor(x => x.DaysAhead).GreaterThan(0);
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
