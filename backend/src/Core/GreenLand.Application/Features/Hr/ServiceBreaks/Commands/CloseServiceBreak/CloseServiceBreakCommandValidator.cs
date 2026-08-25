using FluentValidation;

namespace GreenLand.Application.Features.Hr.ServiceBreaks.Commands.CloseServiceBreak;

public sealed class CloseServiceBreakCommandValidator : AbstractValidator<CloseServiceBreakCommand>
{
    public CloseServiceBreakCommandValidator()
    {
        RuleFor(x => x.ServiceBreakId).NotEmpty();
    }
}
