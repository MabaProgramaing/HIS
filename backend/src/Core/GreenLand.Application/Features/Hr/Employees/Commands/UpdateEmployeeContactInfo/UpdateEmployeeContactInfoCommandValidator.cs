using FluentValidation;

namespace GreenLand.Application.Features.Hr.Employees.Commands.UpdateEmployeeContactInfo;

public sealed class UpdateEmployeeContactInfoCommandValidator : AbstractValidator<UpdateEmployeeContactInfoCommand>
{
    public UpdateEmployeeContactInfoCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.PhoneNumber).MaximumLength(32);
        RuleFor(x => x.MobileNumber).MaximumLength(32);
        RuleFor(x => x.PersonalEmail).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.PersonalEmail));
        RuleFor(x => x.WorkEmail).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.WorkEmail));
        RuleFor(x => x.AddressLine).MaximumLength(300);
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.Country).MaximumLength(100);
    }
}
