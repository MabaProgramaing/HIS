using FluentValidation;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.EscalateGrievance;

public sealed class EscalateGrievanceCommandValidator : AbstractValidator<EscalateGrievanceCommand>
{
    public EscalateGrievanceCommandValidator()
    {
        RuleFor(x => x.GrievanceId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
