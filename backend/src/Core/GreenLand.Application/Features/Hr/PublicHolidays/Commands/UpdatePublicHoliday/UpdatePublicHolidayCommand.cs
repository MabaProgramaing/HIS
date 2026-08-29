using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PublicHolidays.Commands.UpdatePublicHoliday;

/// <summary><see cref="Domain.Entities.Hr.PublicHoliday.HolidayDate"/> is immutable once created (spec
/// §46.1) -- this only corrects the name/type. A wrong date must be deactivated and recreated instead.</summary>
public sealed record UpdatePublicHolidayCommand(
    Guid Id, string Name, HolidayType Type) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:holidays:write";
}
