using FluentValidation;

namespace GreenLand.Application.Features.Emr.PathologyReports.Commands.RecordPathologyReport;

public sealed class RecordPathologyReportCommandValidator : AbstractValidator<RecordPathologyReportCommand>
{
    public RecordPathologyReportCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.SpecimenDescription).NotEmpty().MaximumLength(500);
        RuleFor(x => x.GrossDescription).MaximumLength(4000);
        RuleFor(x => x.MicroscopicDescription).MaximumLength(4000);
    }
}
