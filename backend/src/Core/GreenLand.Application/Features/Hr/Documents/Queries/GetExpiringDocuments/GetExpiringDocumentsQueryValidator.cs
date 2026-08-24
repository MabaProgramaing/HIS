using FluentValidation;

namespace GreenLand.Application.Features.Hr.Documents.Queries.GetExpiringDocuments;

public sealed class GetExpiringDocumentsQueryValidator : AbstractValidator<GetExpiringDocumentsQuery>
{
    public GetExpiringDocumentsQueryValidator()
    {
        RuleFor(x => x.DaysAhead).GreaterThanOrEqualTo(1).LessThanOrEqualTo(365);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
