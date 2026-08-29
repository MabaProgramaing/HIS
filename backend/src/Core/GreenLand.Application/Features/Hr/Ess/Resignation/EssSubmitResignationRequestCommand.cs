using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ResignationRequests.Commands.CreateResignationRequest;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Resignation;

public sealed record EssSubmitResignationRequestCommand(DateOnly RequestedLastWorkingDate, string? Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssSubmitResignationRequestCommandValidator : AbstractValidator<EssSubmitResignationRequestCommand>
{
    public EssSubmitResignationRequestCommandValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(2000);
    }
}

public sealed class EssSubmitResignationRequestCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<EssSubmitResignationRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EssSubmitResignationRequestCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        var command = new CreateResignationRequestCommand(employeeResult.Value.Id, request.RequestedLastWorkingDate, request.Reason);

        return await new CreateResignationRequestCommandHandler(unitOfWork, dbContext).Handle(command, cancellationToken);
    }
}
