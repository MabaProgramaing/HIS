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

/// <summary>
/// The traced command from HIS-238: it had no validator, so a blank amendment reached
/// <c>DischargeSummary.Amend</c>, threw <c>ArgumentException</c>, was caught by nothing (the handler catches
/// only <c>InvalidOperationException</c>) and came back as a 500 reading "An unexpected error occurred."
///
/// <para>
/// <b>The bounds, chosen rather than copied.</b> Sixteen of <c>DischargeSummary</c>'s string properties carry
/// a <c>HasMaxLength</c> in <c>DischargeSummaryConfiguration</c> and <b><c>Amendments</c> is the one that does
/// not</b> -- while being the only one that GROWS, since <c>Amend</c> appends each entry to the previous ones.
/// So this bounds each increment, not the column: 4000 for the amendment text, matching the narrative tier
/// its siblings use (<c>KeyFindings</c>, <c>ProceduresSummary</c>, <c>DischargeMedications</c>), and 1000 for
/// the reason, matching the short-justification tier (<c>AdmissionReason</c>, <c>Diet</c>, <c>Activity</c>).
/// <b>The unbounded column itself is a migration and is left as a follow-up</b>, deliberately: bounding the
/// accumulator is a different decision from bounding what a caller may add to it.
/// </para>
/// </summary>
public sealed class AmendDischargeSummaryCommandValidator : AbstractValidator<AmendDischargeSummaryCommand>
{
    public AmendDischargeSummaryCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();

        // NotEmpty mirrors the domain guard rather than replacing it: the entity keeps its throw, because it
        // is the layer that cannot be bypassed, and this turns the same mistake into a 400 with a field name
        // before it ever gets there.
        RuleFor(x => x.Amendment).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
