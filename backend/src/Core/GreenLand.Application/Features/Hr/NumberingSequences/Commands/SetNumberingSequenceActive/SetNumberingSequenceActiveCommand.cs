using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.NumberingSequences.Commands.SetNumberingSequenceActive;

public sealed record SetNumberingSequenceActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:numbering-sequences:write";
}
