using FluentValidation;

namespace GreenLand.Application.Features.Hr.Vaccination.Queries.ListVaccinationRecords;

public sealed class ListVaccinationRecordsQueryValidator : AbstractValidator<ListVaccinationRecordsQuery>
{
    public ListVaccinationRecordsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
