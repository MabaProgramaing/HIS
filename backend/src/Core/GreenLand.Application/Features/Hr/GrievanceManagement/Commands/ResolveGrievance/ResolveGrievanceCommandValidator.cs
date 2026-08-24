using FluentValidation;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.ResolveGrievance;

public sealed class ResolveGrievanceCommandValidator : AbstractValidator<ResolveGrievanceCommand>
{
    public ResolveGrievanceCommandValidator()
    {
        RuleFor(x => x.GrievanceId).NotEmpty();
        RuleFor(x => x.Outcome).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Notes).MaximumLength(4000);
    }
}
