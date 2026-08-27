using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.CreateAttendanceAdjustmentRequest;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Attendance;

public sealed record EssSubmitAttendanceCorrectionCommand(
    DateOnly AttendanceDate, AttendanceAdjustmentType AdjustmentType,
    DateTimeOffset? RequestedCheckInAt, DateTimeOffset? RequestedCheckOutAt, string Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssSubmitAttendanceCorrectionCommandValidator : AbstractValidator<EssSubmitAttendanceCorrectionCommand>
{
    public EssSubmitAttendanceCorrectionCommandValidator()
    {
        RuleFor(x => x.AdjustmentType).IsInEnum();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
        RuleFor(x => x).Must(x => x.RequestedCheckInAt is not null || x.RequestedCheckOutAt is not null)
            .WithMessage("At least one of the requested check-in or check-out time is required.");
    }
}

public sealed class EssSubmitAttendanceCorrectionCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork)
    : IRequestHandler<EssSubmitAttendanceCorrectionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EssSubmitAttendanceCorrectionCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        var command = new CreateAttendanceAdjustmentRequestCommand(
            employeeResult.Value.Id, request.AttendanceDate, request.AdjustmentType,
            request.RequestedCheckInAt, request.RequestedCheckOutAt, request.Reason);

        return await new CreateAttendanceAdjustmentRequestCommandHandler(unitOfWork).Handle(command, cancellationToken);
    }
}
