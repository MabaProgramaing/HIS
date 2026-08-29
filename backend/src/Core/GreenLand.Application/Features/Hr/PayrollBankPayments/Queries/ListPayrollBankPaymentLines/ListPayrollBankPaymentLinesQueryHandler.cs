using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Common.Services;
using GreenLand.Application.Features.Hr.Employees.DTOs;
using GreenLand.Application.Features.Hr.PayrollBankPayments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Queries.ListPayrollBankPaymentLines;

/// <summary>Masks <see cref="PayrollBankPaymentLineDto.BankAccountNumberSnapshot"/> (spec §176/§124) unless
/// the caller holds <c>hr:employees:pii:read</c> -- the same tier <see cref="EmployeeDto.WithPiiMasked"/>
/// already gates the employee profile's own bank account number behind, reused here rather than minted as a
/// bespoke permission, since it's literally the same account holder's number in a different screen.</summary>
public sealed class ListPayrollBankPaymentLinesQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<ListPayrollBankPaymentLinesQuery, Result<List<PayrollBankPaymentLineDto>>>
{
    public async Task<Result<List<PayrollBankPaymentLineDto>>> Handle(ListPayrollBankPaymentLinesQuery request, CancellationToken cancellationToken)
    {
        var lines = await (
            from l in dbContext.PayrollBankPaymentLines.AsNoTracking()
            where l.PayrollBankBatchId == request.PayrollBankBatchId
            join e in dbContext.Employees.AsNoTracking() on l.EmployeeId equals e.Id
            orderby e.Name.FirstName
            select new PayrollBankPaymentLineDto(
                l.Id, l.PayrollBankBatchId, l.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, l.Amount, l.BankAccountNumberSnapshot,
                l.Status.ToString(), l.RejectionReason))
            .ToListAsync(cancellationToken);

        if (!currentUser.HasPermission(EmployeeDto.PiiPermissionCode))
            lines = lines.Select(l => l with { BankAccountNumberSnapshot = SensitiveDataMasker.MaskExceptLast(l.BankAccountNumberSnapshot) }).ToList();

        return Result.Success(lines);
    }
}
