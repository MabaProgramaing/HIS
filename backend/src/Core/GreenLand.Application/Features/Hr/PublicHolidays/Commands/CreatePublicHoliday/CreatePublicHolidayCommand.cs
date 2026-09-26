using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PublicHolidays.Commands.CreatePublicHoliday;
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

public sealed record CreatePublicHolidayCommand(
    Guid? FacilityId, DateOnly HolidayDate, string Name, HolidayType Type) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:holidays:write";
}
