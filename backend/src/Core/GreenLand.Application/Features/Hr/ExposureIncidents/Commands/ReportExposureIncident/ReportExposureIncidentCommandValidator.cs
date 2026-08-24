using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.ReportExposureIncident;

public sealed class ReportExposureIncidentCommandValidator : AbstractValidator<ReportExposureIncidentCommand>
{
    public ReportExposureIncidentCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.SourceDetails).MaximumLength(2000);
        RuleFor(x => x.ImmediateActionTaken).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.ReportedBy).MaximumLength(200);
    }
}
