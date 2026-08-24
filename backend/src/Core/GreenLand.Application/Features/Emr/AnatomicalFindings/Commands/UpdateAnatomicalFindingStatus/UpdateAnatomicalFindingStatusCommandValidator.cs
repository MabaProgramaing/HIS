using FluentValidation;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.AnatomicalFindings.Commands.UpdateAnatomicalFindingStatus;

public sealed class UpdateAnatomicalFindingStatusCommandValidator : AbstractValidator<UpdateAnatomicalFindingStatusCommand>
{
    public UpdateAnatomicalFindingStatusCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.ResolutionDate).NotEmpty().When(x => x.Status == FindingClinicalStatus.Resolved)
            .WithMessage("A resolution date is required when marking a finding resolved.");
    }
}
