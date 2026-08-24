using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Letters.Commands.CreateLetterTemplate;

public sealed record CreateLetterTemplateCommand(string Code, string Name, LetterType LetterType, string BodyTemplate)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:letters:write";
}
