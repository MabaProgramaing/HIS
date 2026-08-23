using FluentValidation;

namespace GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddSocialHistoryEntry;

public sealed class AddSocialHistoryEntryCommandValidator : AbstractValidator<AddSocialHistoryEntryCommand>
{
    public AddSocialHistoryEntryCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Detail).NotEmpty().MaximumLength(1000);
    }
}
