using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LoansAndAdvances.DTOs;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Queries.ListLoanLedgerEntries;

public sealed record ListLoanLedgerEntriesQuery(Guid LoanId) : IQuery<Result<List<LoanLedgerEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:loans:read";
}
