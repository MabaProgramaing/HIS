using FluentValidation;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Commands.EnrollEmployee;

public sealed class EnrollEmployeeCommandValidator : AbstractValidator<EnrollEmployeeCommand>
{
    public EnrollEmployeeCommandValidator()
    {
        RuleFor(x => x.SessionId).NotEmpty();
        RuleFor(x => x.EmployeeId).NotEmpty();
    }
}
