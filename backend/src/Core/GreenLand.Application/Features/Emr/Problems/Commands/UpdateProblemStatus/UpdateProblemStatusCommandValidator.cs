using FluentValidation;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Problems.Commands.UpdateProblemStatus;

public sealed class UpdateProblemStatusCommandValidator : AbstractValidator<UpdateProblemStatusCommand>
{
    public UpdateProblemStatusCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.ResolvedDate).NotEmpty().When(x => x.Status == ProblemStatus.Resolved)
            .WithMessage("A resolved date is required when marking a problem resolved.");
    }
}
