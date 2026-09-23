using FluentValidation;

namespace GreenLand.Application.Features.Hr.Facilities.Commands.UpdateFacility;

public sealed class UpdateFacilityCommandValidator : AbstractValidator<UpdateFacilityCommand>
{
    public UpdateFacilityCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.ArabicName).MaximumLength(300);
        RuleFor(x => x.Country).MaximumLength(100);
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.TimeZone).MaximumLength(100)
            .Must(FacilityTimeZone.IsResolvable).WithMessage(FacilityTimeZone.Message);
    }
}
