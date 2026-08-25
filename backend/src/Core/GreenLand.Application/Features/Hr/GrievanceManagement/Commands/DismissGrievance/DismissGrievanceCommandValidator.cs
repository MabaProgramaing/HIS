using FluentValidation;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.DismissGrievance;

public sealed class DismissGrievanceCommandValidator : AbstractValidator<DismissGrievanceCommand>
{
    public DismissGrievanceCommandValidator()
    {
        RuleFor(x => x.GrievanceId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
