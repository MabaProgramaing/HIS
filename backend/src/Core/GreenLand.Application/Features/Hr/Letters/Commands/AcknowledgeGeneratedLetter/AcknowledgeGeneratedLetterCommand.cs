using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Letters.Commands.AcknowledgeGeneratedLetter;

public sealed record AcknowledgeGeneratedLetterCommand(Guid Id, string SignedBy) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:letters:write";
}
