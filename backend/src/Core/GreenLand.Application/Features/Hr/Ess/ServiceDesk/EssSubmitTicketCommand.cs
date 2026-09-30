using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ServiceDesk.Commands.CreateHrTicket;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.ServiceDesk;

public sealed record EssSubmitTicketCommand(TicketCategory Category, TicketPriority Priority, string Subject, string Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssSubmitTicketCommandValidator : AbstractValidator<EssSubmitTicketCommand>
{
    public EssSubmitTicketCommandValidator()
    {
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(4000);
    }
}

public sealed class EssSubmitTicketCommandHandler(
    ICurrentEmployeeResolver employeeResolver,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IDocumentNumberGenerator documentNumbers)
    : IRequestHandler<EssSubmitTicketCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EssSubmitTicketCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        var command = new CreateHrTicketCommand(employeeResult.Value.Id, request.Category, request.Priority, request.Subject, request.Description);

        return await new CreateHrTicketCommandHandler(unitOfWork, dateTimeProvider, documentNumbers)
            .Handle(command, cancellationToken);
    }
}
