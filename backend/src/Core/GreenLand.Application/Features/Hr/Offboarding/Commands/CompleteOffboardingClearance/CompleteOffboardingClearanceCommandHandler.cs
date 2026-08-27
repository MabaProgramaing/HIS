using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AccessManagement.Commands.RevokeEmployeeUserAccount;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteOffboardingClearance;

/// <summary>
/// Completes one clearance area, with a real-data precheck for the areas that have a real other system to
/// check against -- everything else is HR's own recorded sign-off (spec §98 gives no automatic source for
/// Finance/Department/Pharmacy/Laboratory/Library clearance, so none is fabricated here):
///  - AssetReturn: fails while any <see cref="EmployeeAsset"/> is still <see cref="EmployeeAssetStatus.Issued"/>.
///  - AccessRevocation: composes <see cref="RevokeEmployeeUserAccountCommandHandler"/> directly (the exact
///    reuse spec §96/Phase 13 built for this) when the employee has a linked account; a never-linked
///    employee has nothing to revoke, which is a real, expected state, not a failure.
///  - LoanSettlement: fails on a positive outstanding <see cref="EmployeeLoan.Balance"/> unless HR passes
///    <see cref="CompleteOffboardingClearanceCommand.AcknowledgeOutstandingBalance"/> -- the real ledger
///    check, with an explicit HR override for "yes, deduct it from the Final Settlement instead."
/// </summary>
public sealed class CompleteOffboardingClearanceCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<CompleteOffboardingClearanceCommand, Result>
{
    public async Task<Result> Handle(CompleteOffboardingClearanceCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OffboardingClearance>();
        var clearance = await repository.GetByIdAsync(request.ClearanceId, cancellationToken);

        if (clearance is null)
            return Result.Failure(Error.NotFound("OffboardingClearance.NotFound", $"Offboarding clearance '{request.ClearanceId}' was not found."));

        if (clearance.Status != OffboardingClearanceStatus.Pending)
            return Result.Failure(Error.Conflict("OffboardingClearance.NotPending", "Only a pending clearance can be completed."));

        var offboardingCase = await unitOfWork.Repository<OffboardingCase>().GetByIdAsync(clearance.OffboardingCaseId, cancellationToken);

        if (offboardingCase is null)
            return Result.Failure(Error.NotFound("OffboardingCase.NotFound", $"Offboarding case '{clearance.OffboardingCaseId}' was not found."));

        var notes = request.Notes;

        switch (clearance.Area)
        {
            case OffboardingClearanceArea.AssetReturn:
            {
                var hasIssuedAssets = await dbContext.EmployeeAssets.AsNoTracking()
                    .AnyAsync(a => a.EmployeeId == offboardingCase.EmployeeId && a.Status == EmployeeAssetStatus.Issued, cancellationToken);

                if (hasIssuedAssets)
                    return Result.Failure(Error.Conflict("OffboardingClearance.AssetsNotReturned", "This employee still has one or more assets in Issued status."));

                break;
            }

            case OffboardingClearanceArea.AccessRevocation:
            {
                var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(offboardingCase.EmployeeId, cancellationToken);

                if (employee?.UserId is not null)
                {
                    var revokeHandler = new RevokeEmployeeUserAccountCommandHandler(unitOfWork, currentUser, auditService);
                    var revokeResult = await revokeHandler.Handle(new RevokeEmployeeUserAccountCommand(offboardingCase.EmployeeId), cancellationToken);

                    if (revokeResult.IsFailure)
                        return revokeResult;
                }
                else
                {
                    notes ??= "No linked user account to revoke.";
                }

                break;
            }

            case OffboardingClearanceArea.LoanSettlement:
            {
                var outstandingBalance = await dbContext.EmployeeLoans.AsNoTracking()
                    .Where(l => l.EmployeeId == offboardingCase.EmployeeId && l.Status == LoanStatus.Active)
                    .SumAsync(l => (decimal?)l.Balance, cancellationToken) ?? 0m;

                if (outstandingBalance > 0 && !request.AcknowledgeOutstandingBalance)
                {
                    return Result.Failure(Error.Conflict(
                        "OffboardingClearance.OutstandingLoanBalance",
                        $"This employee has an outstanding loan balance of {outstandingBalance:0.00}. Settle it first, or acknowledge it will be deducted from the Final Settlement."));
                }

                if (outstandingBalance > 0)
                    notes = $"Outstanding balance of {outstandingBalance:0.00} acknowledged for deduction from the Final Settlement. {notes}".Trim();

                break;
            }
        }

        clearance.Complete(request.CompletedBy, notes, dateTimeProvider.UtcNow);
        repository.Update(clearance);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
