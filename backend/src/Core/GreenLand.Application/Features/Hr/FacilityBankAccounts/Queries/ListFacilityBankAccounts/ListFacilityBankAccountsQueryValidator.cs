using FluentValidation;

namespace GreenLand.Application.Features.Hr.FacilityBankAccounts.Queries.ListFacilityBankAccounts;

public sealed class ListFacilityBankAccountsQueryValidator : AbstractValidator<ListFacilityBankAccountsQuery>
{
    public ListFacilityBankAccountsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
