using FluentValidation;

namespace GreenLand.Application.Features.Hr.Training.Sessions.Commands.CreateSession;

public sealed class CreateSessionCommandValidator : AbstractValidator<CreateSessionCommand>
{
    public CreateSessionCommandValidator()
    {
        RuleFor(x => x.CourseId).NotEmpty();
        RuleFor(x => x.DeliveryMode).IsInEnum();
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate);
        RuleFor(x => x.Location).MaximumLength(300);
        RuleFor(x => x.InstructorName).MaximumLength(200);
        RuleFor(x => x.Capacity).GreaterThan(0).When(x => x.Capacity is not null);
        RuleFor(x => x.Cost).GreaterThanOrEqualTo(0).When(x => x.Cost is not null);
    }
}
