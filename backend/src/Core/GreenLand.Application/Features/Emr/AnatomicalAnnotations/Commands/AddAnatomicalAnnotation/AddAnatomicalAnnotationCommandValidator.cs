using FluentValidation;

namespace GreenLand.Application.Features.Emr.AnatomicalAnnotations.Commands.AddAnatomicalAnnotation;

public sealed class AddAnatomicalAnnotationCommandValidator : AbstractValidator<AddAnatomicalAnnotationCommand>
{
    public AddAnatomicalAnnotationCommandValidator()
    {
        RuleFor(x => x.AnatomicalFindingId).NotEmpty();
        RuleFor(x => x.BodyMapView).IsInEnum();
        RuleFor(x => x.CoordinateX).InclusiveBetween(0m, 1m);
        RuleFor(x => x.CoordinateY).InclusiveBetween(0m, 1m);
        RuleFor(x => x.RegionId).MaximumLength(100);
    }
}
