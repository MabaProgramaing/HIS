using FluentValidation;

namespace GreenLand.Application.Features.Hr.Documents.Commands.UploadEmployeeDocument;

public sealed class UploadEmployeeDocumentCommandValidator : AbstractValidator<UploadEmployeeDocumentCommand>
{
    public UploadEmployeeDocumentCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.DocumentType).IsInEnum();
        RuleFor(x => x.ConfidentialityLevel).IsInEnum();
        RuleFor(x => x.DocumentNumber).MaximumLength(128);
        RuleFor(x => x.Issuer).MaximumLength(256);
        RuleFor(x => x.Country).MaximumLength(128);
        RuleFor(x => x.RelatedEntityType).MaximumLength(64);
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.ContentType).NotEmpty().MaximumLength(128);
        RuleFor(x => x.FileContent).NotNull();
        RuleFor(x => x.ExpiryDate).GreaterThanOrEqualTo(x => x.IssueDate!.Value)
            .When(x => x.ExpiryDate is not null && x.IssueDate is not null);
    }
}
