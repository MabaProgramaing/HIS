using FluentValidation;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.EscalateHrTicket;

public sealed class EscalateHrTicketCommandValidator : AbstractValidator<EscalateHrTicketCommand>
{
    public EscalateHrTicketCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
