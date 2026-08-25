using FluentValidation;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.FileGrievance;

public sealed class FileGrievanceCommandValidator : AbstractValidator<FileGrievanceCommand>
{
    public FileGrievanceCommandValidator()
    {
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.ConfidentialityLevel).IsInEnum();
    }
}
