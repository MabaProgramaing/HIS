using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ServiceDesk.Commands.AddTicketComment;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.ServiceDesk;

public sealed record EssAddMyTicketCommentCommand(Guid TicketId, string Body) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssAddMyTicketCommentCommandValidator : AbstractValidator<EssAddMyTicketCommentCommand>
{
    public EssAddMyTicketCommentCommandValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();
        RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
    }
}

public sealed class EssAddMyTicketCommentCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork)
    : IRequestHandler<EssAddMyTicketCommentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EssAddMyTicketCommentCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        var ticket = await unitOfWork.Repository<HrTicket>().GetByIdAsync(request.TicketId, cancellationToken);

        if (ticket is null)
            return Result.Failure<Guid>(Error.NotFound("HrTicket.NotFound", $"Ticket '{request.TicketId}' was not found."));

        if (ticket.EmployeeId != employeeResult.Value.Id)
            return Result.Failure<Guid>(Error.Forbidden("Ess.NotYourTicket", "You can only comment on your own tickets."));

        var employee = employeeResult.Value;
        var authorName = $"{employee.Name.FirstName} {employee.Name.LastName}";

        var command = new AddTicketCommentCommand(request.TicketId, employee.Id, authorName, request.Body);

        return await new AddTicketCommentCommandHandler(unitOfWork).Handle(command, cancellationToken);
    }
}
