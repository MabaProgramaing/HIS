using FluentValidation;

namespace GreenLand.Application.Features.Hr.Employees.Commands.UpdateEmployeePersonalInfo;

public sealed class UpdateEmployeePersonalInfoCommandValidator : AbstractValidator<UpdateEmployeePersonalInfoCommand>
{
    public UpdateEmployeePersonalInfoCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.MiddleName).MaximumLength(100);
        RuleFor(x => x.Gender).IsInEnum();
        RuleFor(x => x.DateOfBirth).LessThanOrEqualTo(DateOnly.FromDateTime(DateTime.UtcNow.Date));
        RuleFor(x => x.ArabicFullName).MaximumLength(300);
        RuleFor(x => x.PreferredName).MaximumLength(150);
        RuleFor(x => x.Nationality).MaximumLength(100);
        RuleFor(x => x.NationalId).MaximumLength(64);
        RuleFor(x => x.PassportNumber).MaximumLength(64);
        RuleFor(x => x.MaritalStatus).MaximumLength(50);
    }
}
