using FluentValidation;

namespace GreenLand.Application.Features.Hr.Training.Queries.GetExpiringMandatoryTrainings;

public sealed class GetExpiringMandatoryTrainingsQueryValidator : AbstractValidator<GetExpiringMandatoryTrainingsQuery>
{
    public GetExpiringMandatoryTrainingsQueryValidator()
    {
        RuleFor(x => x.DaysAhead).GreaterThanOrEqualTo(1).LessThanOrEqualTo(365);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
