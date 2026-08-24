using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Letters.Commands.GenerateLetter;

public sealed record GenerateLetterCommand(Guid EmployeeId, Guid TemplateId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:letters:write";
}
