using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.CreateShiftSwapRequest;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.ShiftSwap;

/// <summary>Claims an open (unassigned) roster entry for the caller -- a "Pickup" shift-marketplace request where the caller is both requester and target.</summary>
public sealed record EssClaimOpenShiftCommand(Guid RosterEntryId, string? Reason) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssClaimOpenShiftCommandHandler(
    ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IApplicationDbContext dbContext,
    IBusinessRuleEvaluationService businessRuleEvaluationService, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<EssClaimOpenShiftCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EssClaimOpenShiftCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        var command = new CreateShiftSwapRequestCommand(
            ShiftSwapType.Pickup, employeeResult.Value.Id, request.RosterEntryId, employeeResult.Value.Id, null, request.Reason);

        return await new CreateShiftSwapRequestCommandHandler(unitOfWork, dbContext, businessRuleEvaluationService, dateTimeProvider)
            .Handle(command, cancellationToken);
    }
}
