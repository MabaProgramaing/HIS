using FluentValidation;

namespace GreenLand.Application.Features.Hr.RawAttendance.Queries.ListRawAttendanceTransactions;

public sealed class ListRawAttendanceTransactionsQueryValidator : AbstractValidator<ListRawAttendanceTransactionsQuery>
{
    public ListRawAttendanceTransactionsQueryValidator()
    {
        RuleFor(x => x.DateTo).GreaterThanOrEqualTo(x => x.DateFrom);
    }
}
