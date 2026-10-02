using FluentValidation;
using GreenLand.Domain.Entities.Integration;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Commands.SetClientApplicationAccessLimits;

public sealed class SetClientApplicationAccessLimitsCommandValidator : AbstractValidator<SetClientApplicationAccessLimitsCommand>
{
    public SetClientApplicationAccessLimitsCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.AllowedIpRanges).NotNull();
        RuleFor(x => x.AllowedIpRanges.Count).LessThanOrEqualTo(50).When(x => x.AllowedIpRanges is not null);
        RuleForEach(x => x.AllowedIpRanges)
            .Must(entry => IpAllowList.Normalize(entry) is not null)
            .WithMessage("'{PropertyValue}' is not an IP address or CIDR range.");
        RuleFor(x => x.RateLimitPerMinute).InclusiveBetween(1, ClientApplication.MaxRateLimitPerMinute).When(x => x.RateLimitPerMinute is not null);
    }
}
