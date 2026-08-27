using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkloadAssessments.Commands.CreateWorkloadAssessment;

public sealed class CreateWorkloadAssessmentCommandValidator : AbstractValidator<CreateWorkloadAssessmentCommand>
{
    public CreateWorkloadAssessmentCommandValidator()
    {
        RuleFor(x => x.OrgUnitId).NotEmpty();
        RuleFor(x => x.PeriodEnd).GreaterThanOrEqualTo(x => x.PeriodStart).WithMessage("Period end cannot be before the period start.");

        RuleFor(x => x.PatientVolume).GreaterThanOrEqualTo(0).When(x => x.PatientVolume is not null);
        RuleFor(x => x.BedOccupancy).GreaterThanOrEqualTo(0).When(x => x.BedOccupancy is not null);
        RuleFor(x => x.Admissions).GreaterThanOrEqualTo(0).When(x => x.Admissions is not null);
        RuleFor(x => x.ErVisits).GreaterThanOrEqualTo(0).When(x => x.ErVisits is not null);
        RuleFor(x => x.Surgeries).GreaterThanOrEqualTo(0).When(x => x.Surgeries is not null);
        RuleFor(x => x.Procedures).GreaterThanOrEqualTo(0).When(x => x.Procedures is not null);
        RuleFor(x => x.LabTests).GreaterThanOrEqualTo(0).When(x => x.LabTests is not null);
        RuleFor(x => x.ImagingStudies).GreaterThanOrEqualTo(0).When(x => x.ImagingStudies is not null);
        RuleFor(x => x.NursingHours).GreaterThanOrEqualTo(0).When(x => x.NursingHours is not null);
        RuleFor(x => x.PatientAcuityScore).GreaterThanOrEqualTo(0).When(x => x.PatientAcuityScore is not null);
        RuleFor(x => x.ServiceDemandIndex).GreaterThanOrEqualTo(0).When(x => x.ServiceDemandIndex is not null);
    }
}
