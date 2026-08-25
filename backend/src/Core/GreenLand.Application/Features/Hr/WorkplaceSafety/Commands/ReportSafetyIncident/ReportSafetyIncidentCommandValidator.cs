using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.ReportSafetyIncident;

public sealed class ReportSafetyIncidentCommandValidator : AbstractValidator<ReportSafetyIncidentCommand>
{
    public ReportSafetyIncidentCommandValidator()
    {
        RuleFor(x => x.FacilityId).NotEmpty();
        RuleFor(x => x.ReportedByEmployeeId).NotEmpty();
        RuleFor(x => x.Location).MaximumLength(500);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
    }
}
