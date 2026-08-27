using FluentValidation;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.ResolveHrTicket;

public sealed class ResolveHrTicketCommandValidator : AbstractValidator<ResolveHrTicketCommand>
{
    public ResolveHrTicketCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ResolutionNotes).NotEmpty().MaximumLength(4000);
    }
}
