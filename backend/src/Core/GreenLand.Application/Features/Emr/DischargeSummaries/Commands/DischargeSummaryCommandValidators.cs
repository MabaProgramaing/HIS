using FluentValidation;

namespace GreenLand.Application.Features.Emr.DischargeSummaries.Commands;

public sealed class CreateDischargeSummaryCommandValidator : AbstractValidator<CreateDischargeSummaryCommand>
{
    public CreateDischargeSummaryCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
    }
}

public sealed class UpdateDischargeSummaryCommandValidator : AbstractValidator<UpdateDischargeSummaryCommand>
{
    public UpdateDischargeSummaryCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.AdmissionReason).MaximumLength(1000);
        RuleFor(x => x.AdmissionDiagnosisText).MaximumLength(500);
        RuleFor(x => x.FinalDiagnosisText).MaximumLength(500);
        RuleFor(x => x.RelevantHistory).MaximumLength(4000);
        RuleFor(x => x.KeyFindings).MaximumLength(4000);
        RuleFor(x => x.ProceduresSummary).MaximumLength(4000);
        RuleFor(x => x.SurgerySummary).MaximumLength(4000);
        RuleFor(x => x.LaboratorySummary).MaximumLength(4000);
        RuleFor(x => x.RadiologySummary).MaximumLength(4000);
        RuleFor(x => x.HospitalCourse).MaximumLength(8000);
        RuleFor(x => x.ConditionAtDischarge).MaximumLength(2000);
        RuleFor(x => x.DischargeMedications).MaximumLength(4000);
        RuleFor(x => x.FollowUpInstructions).MaximumLength(4000);
        RuleFor(x => x.Diet).MaximumLength(1000);
        RuleFor(x => x.Activity).MaximumLength(1000);
        RuleFor(x => x.WarningSigns).MaximumLength(2000);
    }
}
