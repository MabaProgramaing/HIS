using FluentValidation;

namespace GreenLand.Application.Features.Hr.Documents.Commands.VerifyEmployeeDocument;

public sealed class VerifyEmployeeDocumentCommandValidator : AbstractValidator<VerifyEmployeeDocumentCommand>
{
    public VerifyEmployeeDocumentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
