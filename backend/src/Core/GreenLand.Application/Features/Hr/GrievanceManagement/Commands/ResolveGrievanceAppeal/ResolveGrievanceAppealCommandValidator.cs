using FluentValidation;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.ResolveGrievanceAppeal;

public sealed class ResolveGrievanceAppealCommandValidator : AbstractValidator<ResolveGrievanceAppealCommand>
{
    public ResolveGrievanceAppealCommandValidator()
    {
        RuleFor(x => x.GrievanceId).NotEmpty();
        RuleFor(x => x.Outcome).NotEmpty().MaximumLength(2000);
    }
}
