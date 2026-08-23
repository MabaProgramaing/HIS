using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.Queries.ListWorkforceEstablishments;

public sealed class ListWorkforceEstablishmentsQueryValidator : AbstractValidator<ListWorkforceEstablishmentsQuery>
{
    public ListWorkforceEstablishmentsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
