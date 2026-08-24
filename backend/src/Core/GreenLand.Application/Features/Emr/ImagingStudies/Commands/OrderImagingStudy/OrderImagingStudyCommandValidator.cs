using FluentValidation;

namespace GreenLand.Application.Features.Emr.ImagingStudies.Commands.OrderImagingStudy;

public sealed class OrderImagingStudyCommandValidator : AbstractValidator<OrderImagingStudyCommand>
{
    public OrderImagingStudyCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Modality).IsInEnum();
        RuleFor(x => x.BodyPart).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Laterality).IsInEnum();
        RuleFor(x => x.Indication).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.SourceFacility).NotEmpty().When(x => x.IsExternal)
            .WithMessage("Source facility is required for an external study.");
        RuleFor(x => x.StudyInstanceUid).MaximumLength(128);
        RuleFor(x => x.SeriesInstanceUid).MaximumLength(128);
        RuleFor(x => x.SopInstanceUid).MaximumLength(128);
        RuleFor(x => x.StudyInstanceUid).Empty().When(x => !x.IsExternal)
            .WithMessage("DICOM identifiers can only be recorded for an external study.");
        RuleFor(x => x.SeriesInstanceUid).Empty().When(x => !x.IsExternal)
            .WithMessage("DICOM identifiers can only be recorded for an external study.");
        RuleFor(x => x.SopInstanceUid).Empty().When(x => !x.IsExternal)
            .WithMessage("DICOM identifiers can only be recorded for an external study.");
    }
}
