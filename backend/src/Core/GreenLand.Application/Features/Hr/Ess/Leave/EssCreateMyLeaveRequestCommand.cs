using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.Commands.CreateLeaveRequest;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Leave;

public sealed record EssCreateMyLeaveRequestCommand(
    Guid LeaveTypeId, DateOnly StartDate, DateOnly EndDate, bool IsHalfDay, string? Reason, Guid? AttachmentDocumentId)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssCreateMyLeaveRequestCommandValidator : AbstractValidator<EssCreateMyLeaveRequestCommand>
{
    public EssCreateMyLeaveRequestCommandValidator()
    {
        RuleFor(x => x.LeaveTypeId).NotEmpty();
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate);
        RuleFor(x => x.Reason).MaximumLength(2000);
        RuleFor(x => x).Must(x => !x.IsHalfDay || x.StartDate == x.EndDate)
            .WithMessage("A half-day request must have the same start and end date.");
    }
}

public sealed class EssCreateMyLeaveRequestCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<EssCreateMyLeaveRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EssCreateMyLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        var command = new CreateLeaveRequestCommand(
            employeeResult.Value.Id, request.LeaveTypeId, request.StartDate, request.EndDate,
            request.IsHalfDay, request.Reason, request.AttachmentDocumentId);

        return await new CreateLeaveRequestCommandHandler(unitOfWork, dbContext).Handle(command, cancellationToken);
    }
}
