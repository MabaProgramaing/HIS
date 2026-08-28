using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.CreateShiftSwapRequest;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.ShiftSwap;

/// <summary>Propose a swap: the caller offers their own <paramref name="RequesterEntryId"/> shift for a named colleague's <paramref name="TargetEntryId"/> shift.</summary>
public sealed record EssCreateShiftSwapRequestCommand(Guid RequesterEntryId, Guid TargetEmployeeId, Guid TargetEntryId, string? Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssCreateShiftSwapRequestCommandValidator : AbstractValidator<EssCreateShiftSwapRequestCommand>
{
    public EssCreateShiftSwapRequestCommandValidator()
    {
        RuleFor(x => x.RequesterEntryId).NotEmpty();
        RuleFor(x => x.TargetEmployeeId).NotEmpty();
        RuleFor(x => x.TargetEntryId).NotEmpty();
    }
}

public sealed class EssCreateShiftSwapRequestCommandHandler(
    ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IApplicationDbContext dbContext,
    IBusinessRuleEvaluationService businessRuleEvaluationService, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<EssCreateShiftSwapRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EssCreateShiftSwapRequestCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        var command = new CreateShiftSwapRequestCommand(
            Domain.Entities.Hr.ShiftSwapType.Swap, employeeResult.Value.Id, request.RequesterEntryId,
            request.TargetEmployeeId, request.TargetEntryId, request.Reason);

        return await new CreateShiftSwapRequestCommandHandler(unitOfWork, dbContext, businessRuleEvaluationService, dateTimeProvider)
            .Handle(command, cancellationToken);
    }
}
