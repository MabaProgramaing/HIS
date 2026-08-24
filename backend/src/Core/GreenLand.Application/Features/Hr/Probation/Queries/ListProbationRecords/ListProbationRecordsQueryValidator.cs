using FluentValidation;

namespace GreenLand.Application.Features.Hr.Probation.Queries.ListProbationRecords;

public sealed class ListProbationRecordsQueryValidator : AbstractValidator<ListProbationRecordsQuery>
{
    public ListProbationRecordsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
