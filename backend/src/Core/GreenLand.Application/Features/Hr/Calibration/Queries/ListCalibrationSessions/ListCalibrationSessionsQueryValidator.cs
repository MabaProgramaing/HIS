using FluentValidation;

namespace GreenLand.Application.Features.Hr.Calibration.Queries.ListCalibrationSessions;

public sealed class ListCalibrationSessionsQueryValidator : AbstractValidator<ListCalibrationSessionsQuery>
{
    public ListCalibrationSessionsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
