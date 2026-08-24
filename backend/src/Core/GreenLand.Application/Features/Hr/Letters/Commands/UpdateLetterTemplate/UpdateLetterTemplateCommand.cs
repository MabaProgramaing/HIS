using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Letters.Commands.UpdateLetterTemplate;

public sealed record UpdateLetterTemplateCommand(Guid Id, string Name, LetterType LetterType, string BodyTemplate)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:letters:write";
}
