using FluentValidation;

namespace GreenLand.Application.Features.Hr.Facilities.Commands.CreateFacility;

public sealed class CreateFacilityCommandValidator : AbstractValidator<CreateFacilityCommand>
{
    public CreateFacilityCommandValidator()
    {
        RuleFor(x => x.OrganizationId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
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
