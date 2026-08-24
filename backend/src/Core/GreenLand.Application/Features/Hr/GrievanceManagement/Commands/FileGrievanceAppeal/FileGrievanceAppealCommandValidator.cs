using FluentValidation;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.FileGrievanceAppeal;

public sealed class FileGrievanceAppealCommandValidator : AbstractValidator<FileGrievanceAppealCommand>
{
    public FileGrievanceAppealCommandValidator()
    {
        RuleFor(x => x.GrievanceId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
