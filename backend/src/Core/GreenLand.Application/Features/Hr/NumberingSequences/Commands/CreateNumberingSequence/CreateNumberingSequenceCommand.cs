using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.NumberingSequences.Commands.CreateNumberingSequence;

/// <summary><paramref name="FacilityId"/> null means a company-wide sequence, matching
/// <see cref="PayrollComponent"/>/<see cref="LeavePolicy"/>/<see cref="PublicHoliday"/>'s own convention.</summary>
public sealed record CreateNumberingSequenceCommand(
    Guid? FacilityId,
    NumberingSequenceType SequenceType,
    string Prefix,
    int Padding,
    int StartingValue) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:numbering-sequences:write";
}
