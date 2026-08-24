using FluentValidation;

namespace GreenLand.Application.Features.Emr.Consultations.Commands.CompleteConsultation;

public sealed class CompleteConsultationCommandValidator : AbstractValidator<CompleteConsultationCommand>
{
    public CompleteConsultationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Response).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Recommendations).MaximumLength(2000);
        RuleFor(x => x.FollowUpInstructions).MaximumLength(1000);
    }
}
