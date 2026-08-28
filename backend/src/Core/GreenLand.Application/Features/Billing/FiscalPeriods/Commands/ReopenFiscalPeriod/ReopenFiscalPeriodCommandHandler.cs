using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.FiscalPeriods.Commands.ReopenFiscalPeriod;

public sealed class ReopenFiscalPeriodCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<ReopenFiscalPeriodCommand, Result>
{
    public async Task<Result> Handle(ReopenFiscalPeriodCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FiscalPeriod>();
        var fiscalPeriod = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (fiscalPeriod is null)
            return Result.Failure(Error.NotFound("FiscalPeriod.NotFound", $"Fiscal period '{request.Id}' was not found."));

        try
        {
            fiscalPeriod.Reopen();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("FiscalPeriod.InvalidTransition", ex.Message));
        }

        repository.Update(fiscalPeriod);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.FiscalPeriodReopened, AuditResults.Success,
            actorUserId: currentUser.UserId, actorUsername: currentUser.Username,
            metadata: $"{{\"fiscalPeriodId\":\"{fiscalPeriod.Id}\",\"name\":\"{fiscalPeriod.Name}\"}}", cancellationToken: cancellationToken);

        return Result.Success();
    }
}
