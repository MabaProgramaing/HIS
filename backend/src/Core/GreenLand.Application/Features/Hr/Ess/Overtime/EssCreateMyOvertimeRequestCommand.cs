using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Overtime.Commands.CreateOvertimeRequest;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Overtime;

public sealed record EssCreateMyOvertimeRequestCommand(OvertimeType Type, DateOnly OvertimeDate, decimal RequestedHours, string? Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssCreateMyOvertimeRequestCommandValidator : AbstractValidator<EssCreateMyOvertimeRequestCommand>
{
    public EssCreateMyOvertimeRequestCommandValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.RequestedHours).GreaterThan(0);
        RuleFor(x => x.Reason).MaximumLength(2000);
    }
}

public sealed class EssCreateMyOvertimeRequestCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<EssCreateMyOvertimeRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EssCreateMyOvertimeRequestCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        var command = new CreateOvertimeRequestCommand(
            employeeResult.Value.Id, employeeResult.Value.Id, request.Type, request.OvertimeDate, request.RequestedHours, request.Reason);

        return await new CreateOvertimeRequestCommandHandler(unitOfWork, dbContext).Handle(command, cancellationToken);
    }
}
