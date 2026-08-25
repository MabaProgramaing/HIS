using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.MarkExperienceCertificateIssued;

public sealed class MarkExperienceCertificateIssuedCommandValidator : AbstractValidator<MarkExperienceCertificateIssuedCommand>
{
    public MarkExperienceCertificateIssuedCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
    }
}
