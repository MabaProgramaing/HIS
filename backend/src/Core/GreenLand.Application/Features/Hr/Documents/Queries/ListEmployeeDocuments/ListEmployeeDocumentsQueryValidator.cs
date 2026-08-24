using FluentValidation;

namespace GreenLand.Application.Features.Hr.Documents.Queries.ListEmployeeDocuments;

public sealed class ListEmployeeDocumentsQueryValidator : AbstractValidator<ListEmployeeDocumentsQuery>
{
    public ListEmployeeDocumentsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
