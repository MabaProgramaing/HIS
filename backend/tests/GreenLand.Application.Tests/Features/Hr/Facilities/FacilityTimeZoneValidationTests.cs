using GreenLand.Application.Features.Hr.Facilities;
using GreenLand.Application.Features.Hr.Facilities.Commands.CreateFacility;
using GreenLand.Application.Features.Hr.Facilities.Commands.UpdateFacility;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.Facilities;

/// <summary>
/// A facility's time zone is the clock every attendance window is computed against. Both validators
/// checked it for length only, so any string up to 100 characters was stored -- and
/// AttendanceRecalculationRunner then silently fell back to UTC, putting a whole facility's shift
/// boundaries, lateness and overtime hours out with nothing to show for it but wrong numbers.
/// </summary>
public class FacilityTimeZoneValidationTests
{
    private readonly CreateFacilityCommandValidator _create = new();
    private readonly UpdateFacilityCommandValidator _update = new();

    private static CreateFacilityCommand CreateWith(string? timeZone) =>
        new(Guid.NewGuid(), "F1", "Main Hospital", FacilityType.Hospital, null, null, null, null, timeZone, null);

    private static UpdateFacilityCommand UpdateWith(string? timeZone) =>
        new(Guid.NewGuid(), "Main Hospital", FacilityType.Hospital, null, null, null, null, timeZone, null);

    [Fact]
    public void An_unrecognised_time_zone_is_refused_on_create()
    {
        Assert.False(_create.Validate(CreateWith("Middle Earth/Shire")).IsValid);
    }

    [Fact]
    public void An_unrecognised_time_zone_is_refused_on_update()
    {
        Assert.False(_update.Validate(UpdateWith("Middle Earth/Shire")).IsValid);
    }

    [Theory]
    [InlineData("Asia/Hebron")]
    [InlineData("UTC")]
    public void A_real_iana_id_is_accepted(string timeZone)
    {
        Assert.True(_create.Validate(CreateWith(timeZone)).IsValid);
        Assert.True(_update.Validate(UpdateWith(timeZone)).IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Leaving_it_unset_stays_allowed(string? timeZone)
    {
        // Blank means "not configured", which the runner deliberately treats as UTC. Only a value that
        // looks configured and is not resolvable is a mistake.
        Assert.True(_create.Validate(CreateWith(timeZone)).IsValid);
        Assert.True(FacilityTimeZone.IsResolvable(timeZone));
    }
}
