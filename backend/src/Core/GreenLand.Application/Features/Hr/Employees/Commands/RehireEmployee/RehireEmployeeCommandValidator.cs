using FluentValidation;

namespace GreenLand.Application.Features.Hr.Employees.Commands.RehireEmployee;

public sealed class RehireEmployeeCommandValidator : AbstractValidator<RehireEmployeeCommand>
{
    public RehireEmployeeCommandValidator()
    {
        RuleFor(x => x.PreviousEmployeeId).NotEmpty();
        RuleFor(x => x.EmployeeNumber).NotEmpty().MaximumLength(32);
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.MiddleName).MaximumLength(100);
        RuleFor(x => x.Gender).IsInEnum();
        RuleFor(x => x.DateOfBirth).LessThanOrEqualTo(DateOnly.FromDateTime(DateTime.UtcNow.Date));
        RuleFor(x => x.EmployeeType).IsInEnum();
        RuleFor(x => x.PositionId).NotEmpty();
        RuleFor(x => x.Fte).GreaterThan(0).LessThanOrEqualTo(1);
        RuleFor(x => x.ArabicFullName).MaximumLength(300);
        RuleFor(x => x.PreferredName).MaximumLength(150);
        RuleFor(x => x.Nationality).MaximumLength(100);
        RuleFor(x => x.NationalId).MaximumLength(64);
        RuleFor(x => x.PassportNumber).MaximumLength(64);
        RuleFor(x => x.MaritalStatus).MaximumLength(50);
        RuleFor(x => x.PhoneNumber).MaximumLength(32);
        RuleFor(x => x.MobileNumber).MaximumLength(32);
        RuleFor(x => x.PersonalEmail).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.PersonalEmail));
        RuleFor(x => x.WorkEmail).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.WorkEmail));
        RuleFor(x => x.AddressLine).MaximumLength(300);
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.Country).MaximumLength(100);
    }
}
