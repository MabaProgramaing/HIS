using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PublicHolidays.Commands.UpdatePublicHoliday;

public sealed record UpdatePublicHolidayCommand(
    Guid Id, DateOnly HolidayDate, string Name, HolidayType Type) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:holidays:write";
}
