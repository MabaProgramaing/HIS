using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PublicHolidays.Commands.CreatePublicHoliday;

public sealed record CreatePublicHolidayCommand(
    Guid? FacilityId, DateOnly HolidayDate, string Name, HolidayType Type) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:holidays:write";
}
