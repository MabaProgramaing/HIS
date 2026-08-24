using FluentValidation;

namespace GreenLand.Application.Features.Hr.PublicHolidays.Commands.CreatePublicHoliday;

public sealed class CreatePublicHolidayCommandValidator : AbstractValidator<CreatePublicHolidayCommand>
{
    public CreatePublicHolidayCommandValidator()
    {
        RuleFor(x => x.HolidayDate).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Type).IsInEnum();
    }
}
