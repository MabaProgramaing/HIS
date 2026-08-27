using FluentValidation;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.CreateHrTicket;

public sealed class CreateHrTicketCommandValidator : AbstractValidator<CreateHrTicketCommand>
{
    public CreateHrTicketCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(4000);
    }
}
