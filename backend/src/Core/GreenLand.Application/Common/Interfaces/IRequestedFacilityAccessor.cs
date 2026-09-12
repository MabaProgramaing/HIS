namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// The facility the caller asked to work in on this request -- the inventory shell's facility
/// context, carried as a <c>facilityId</c> query parameter. A transport concern surfaced to the
/// pipeline so no controller has to bind it by hand; <c>RequestedFacilityBehavior</c> reads it.
/// Null when the request named none. Never trusted on its own: <c>FacilityScopeBehavior</c> still
/// overrides it for a restricted caller.
/// </summary>
public interface IRequestedFacilityAccessor
{
    Guid? RequestedFacilityId { get; }
}
