using FluentValidation;

namespace GreenLand.Application.Features.Emr.PathologyReports.Commands.AmendPathologyReport;

public sealed class AmendPathologyReportCommandValidator : AbstractValidator<AmendPathologyReportCommand>
{
    public AmendPathologyReportCommandValidator()
    {
        RuleFor(x => x.PathologyReportId).NotEmpty();
        RuleFor(x => x.AmendedText).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
