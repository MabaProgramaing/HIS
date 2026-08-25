using FluentValidation;

namespace GreenLand.Application.Features.Hr.Training.Queries.GetTrainingComplianceMatrix;

public sealed class GetTrainingComplianceMatrixQueryValidator : AbstractValidator<GetTrainingComplianceMatrixQuery>
{
    public GetTrainingComplianceMatrixQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
