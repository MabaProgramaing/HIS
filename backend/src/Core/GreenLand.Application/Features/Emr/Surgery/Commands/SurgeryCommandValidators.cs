using FluentValidation;

namespace GreenLand.Application.Features.Emr.Surgery.Commands;

public sealed class BookSurgeryCaseCommandValidator : AbstractValidator<BookSurgeryCaseCommand>
{
    public BookSurgeryCaseCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.PrimarySurgeonId).NotEmpty();
        RuleFor(x => x.Laterality).IsInEnum();
        RuleFor(x => x.PlannedProcedureName).MaximumLength(300);
        RuleFor(x => x.PreOperativeDiagnosisText).MaximumLength(500);
        RuleFor(x => x.AnatomicalSite).MaximumLength(200);
        RuleFor(x => x.Assistants).MaximumLength(500);
        RuleFor(x => x.TheatreLocation).MaximumLength(200);
    }
}

public sealed class RecordPreOperativeCommandValidator : AbstractValidator<RecordPreOperativeCommand>
{
    public RecordPreOperativeCommandValidator()
    {
        RuleFor(x => x.SurgeryCaseId).NotEmpty();
        RuleFor(x => x.PreOperativeAssessment).MaximumLength(4000);
        RuleFor(x => x.AsaClassification).MaximumLength(100);
        RuleFor(x => x.PreOperativeRisks).MaximumLength(2000);
    }
}

public sealed class RecordIntraOperativeCommandValidator : AbstractValidator<RecordIntraOperativeCommand>
{
    public RecordIntraOperativeCommandValidator()
    {
        RuleFor(x => x.SurgeryCaseId).NotEmpty();
        RuleFor(x => x.PerformedProcedureName).MaximumLength(300);
        RuleFor(x => x.OperativeFindings).MaximumLength(4000);
        RuleFor(x => x.ImplantsUsed).MaximumLength(2000);
        RuleFor(x => x.MaterialsUsed).MaximumLength(2000);
        RuleFor(x => x.EstimatedBloodLoss).MaximumLength(100);
        RuleFor(x => x.EstimatedBloodLossMl).InclusiveBetween(0, 50_000).When(x => x.EstimatedBloodLossMl is not null);
        RuleFor(x => x.IntraOperativeComplications).MaximumLength(2000);
    }
}

public sealed class RecordPostOperativeCommandValidator : AbstractValidator<RecordPostOperativeCommand>
{
    public RecordPostOperativeCommandValidator()
    {
        RuleFor(x => x.SurgeryCaseId).NotEmpty();
        RuleFor(x => x.PostOperativeDiagnosisText).MaximumLength(500);
        RuleFor(x => x.RecoveryNotes).MaximumLength(4000);
        RuleFor(x => x.PostOperativeInstructions).MaximumLength(4000);
        RuleFor(x => x.OperativeReport).MaximumLength(16000);
    }
}

public sealed class CancelSurgeryCaseCommandValidator : AbstractValidator<CancelSurgeryCaseCommand>
{
    public CancelSurgeryCaseCommandValidator()
    {
        RuleFor(x => x.SurgeryCaseId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}

public sealed class StartAnaesthesiaAssessmentCommandValidator : AbstractValidator<StartAnaesthesiaAssessmentCommand>
{
    public StartAnaesthesiaAssessmentCommandValidator()
    {
        RuleFor(x => x.SurgeryCaseId).NotEmpty();
        RuleFor(x => x.AnaesthesiaType).IsInEnum();
        RuleFor(x => x.AsaClassification).MaximumLength(100);
        RuleFor(x => x.AirwayAssessment).MaximumLength(500);
        RuleFor(x => x.RelevantHistory).MaximumLength(4000);
        RuleFor(x => x.FastingStatus).MaximumLength(200);
        RuleFor(x => x.AnaesthesiaPlan).MaximumLength(4000);
        RuleFor(x => x.IdentifiedRisks).MaximumLength(2000);
    }
}

public sealed class UpdateAnaesthesiaAssessmentCommandValidator : AbstractValidator<UpdateAnaesthesiaAssessmentCommand>
{
    public UpdateAnaesthesiaAssessmentCommandValidator()
    {
        RuleFor(x => x.AnaesthesiaRecordId).NotEmpty();
        RuleFor(x => x.AnaesthesiaType).IsInEnum();
        RuleFor(x => x.AsaClassification).MaximumLength(100);
        RuleFor(x => x.AirwayAssessment).MaximumLength(500);
        RuleFor(x => x.RelevantHistory).MaximumLength(4000);
        RuleFor(x => x.FastingStatus).MaximumLength(200);
        RuleFor(x => x.AnaesthesiaPlan).MaximumLength(4000);
        RuleFor(x => x.IdentifiedRisks).MaximumLength(2000);
    }
}

public sealed class LogAnaesthesiaEventCommandValidator : AbstractValidator<LogAnaesthesiaEventCommand>
{
    public LogAnaesthesiaEventCommandValidator()
    {
        RuleFor(x => x.AnaesthesiaRecordId).NotEmpty();
        RuleFor(x => x.EventType).IsInEnum();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Dose).MaximumLength(100);
        RuleFor(x => x.Route).MaximumLength(100);
        RuleFor(x => x.DoseValue).GreaterThan(0).When(x => x.DoseValue is not null);
        RuleFor(x => x.DoseUnitItemId).NotNull().When(x => x.DoseValue is not null)
            .WithMessage("A dose value needs a dose unit.");
        RuleFor(x => x.DoseValue).NotNull().When(x => x.DoseUnitItemId is not null)
            .WithMessage("A dose unit needs a dose value.");
        RuleFor(x => x.HeartRate).InclusiveBetween(0, 350).When(x => x.HeartRate.HasValue);
        RuleFor(x => x.SystolicBloodPressure).InclusiveBetween(0, 300).When(x => x.SystolicBloodPressure.HasValue);
        RuleFor(x => x.DiastolicBloodPressure).InclusiveBetween(0, 250).When(x => x.DiastolicBloodPressure.HasValue);
        RuleFor(x => x.OxygenSaturation).InclusiveBetween(0, 100).When(x => x.OxygenSaturation.HasValue);
    }
}

public sealed class CompleteAnaesthesiaCommandValidator : AbstractValidator<CompleteAnaesthesiaCommand>
{
    public CompleteAnaesthesiaCommandValidator()
    {
        RuleFor(x => x.AnaesthesiaRecordId).NotEmpty();
        RuleFor(x => x.AldreteScore).InclusiveBetween(0, 10).When(x => x.AldreteScore.HasValue);
        RuleFor(x => x.RecoveryNotes).MaximumLength(4000);
        RuleFor(x => x.PostAnaestheticInstructions).MaximumLength(4000);
    }
}
