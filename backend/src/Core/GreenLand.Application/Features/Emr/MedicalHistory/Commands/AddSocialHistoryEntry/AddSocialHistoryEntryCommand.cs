using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddSocialHistoryEntry;

public sealed record AddSocialHistoryEntryCommand(Guid PatientId, SocialHistoryCategory Category, string Detail)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:history:write";
}
