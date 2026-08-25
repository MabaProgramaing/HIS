using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.RecordExposureFollowUpTestResult;

public sealed class RecordExposureFollowUpTestResultCommandValidator : AbstractValidator<RecordExposureFollowUpTestResultCommand>
{
    public RecordExposureFollowUpTestResultCommandValidator()
    {
        RuleFor(x => x.TestId).NotEmpty();
        RuleFor(x => x.Result).NotEmpty().MaximumLength(2000);
    }
}
