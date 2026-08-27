using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.FiscalYears.Commands.ReopenFiscalYear;

public sealed class ReopenFiscalYearCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<ReopenFiscalYearCommand, Result>
{
    public async Task<Result> Handle(ReopenFiscalYearCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FiscalYear>();
        var fiscalYear = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (fiscalYear is null)
            return Result.Failure(Error.NotFound("FiscalYear.NotFound", $"Fiscal year '{request.Id}' was not found."));

        try
        {
            fiscalYear.Reopen();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("FiscalYear.InvalidTransition", ex.Message));
        }

        repository.Update(fiscalYear);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.FiscalYearReopened, AuditResults.Success,
            actorUserId: currentUser.UserId, actorUsername: currentUser.Username,
            metadata: $"{{\"fiscalYearId\":\"{fiscalYear.Id}\",\"code\":\"{fiscalYear.Code}\"}}", cancellationToken: cancellationToken);

        return Result.Success();
    }
}
