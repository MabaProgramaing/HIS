using FluentValidation;

namespace GreenLand.Application.Features.Hr.RawAttendance.Commands.IngestDevicePunches;

public sealed class IngestDevicePunchesCommandValidator : AbstractValidator<IngestDevicePunchesCommand>
{
    public IngestDevicePunchesCommandValidator()
    {
        RuleFor(x => x.DeviceId).NotEmpty();
        RuleFor(x => x.Punches).NotEmpty();
        RuleForEach(x => x.Punches).ChildRules(punch =>
        {
            punch.RuleFor(p => p.EmployeeId).NotEmpty();
            punch.RuleFor(p => p.PunchType).IsInEnum();
            punch.RuleFor(p => p.Location).MaximumLength(200);
        });
    }
}
