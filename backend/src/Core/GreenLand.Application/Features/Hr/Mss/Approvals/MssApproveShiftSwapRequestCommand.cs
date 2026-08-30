using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.ApproveShiftSwapRequest;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Mss.Approvals;

public sealed record MssApproveShiftSwapRequestCommand(Guid Id, string? Comments) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssApproveShiftSwapRequestCommandHandler(
    ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider,
    IApplicationDbContext dbContext, IBusinessRuleEvaluationService businessRuleEvaluationService)
    : IRequestHandler<MssApproveShiftSwapRequestCommand, Result>
{
    public async Task<Result> Handle(MssApproveShiftSwapRequestCommand request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure(teamResult.FirstError);

        var swapRequest = await unitOfWork.Repository<ShiftSwapRequest>().GetByIdAsync(request.Id, cancellationToken);

        if (swapRequest is null)
            return Result.Failure(Error.NotFound("ShiftSwapRequest.NotFound", $"Shift swap request '{request.Id}' was not found."));

        if (!teamResult.Value.Includes(swapRequest.RequesterEmployeeId))
            return Result.Failure(Error.Forbidden("Mss.NotYourTeam", "This shift swap request does not belong to a member of your team."));

        var command = new ApproveShiftSwapRequestCommand(request.Id, teamResult.Value.Manager.Id, request.Comments);

        return await new ApproveShiftSwapRequestCommandHandler(unitOfWork, dateTimeProvider, dbContext, businessRuleEvaluationService)
            .Handle(command, cancellationToken);
    }
}
