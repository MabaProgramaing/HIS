using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Patients.Commands.ClassifyPatientConfidentiality;

public sealed record ClassifyPatientConfidentialityCommand(Guid Id, PatientConfidentialityLevel Level) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:patients:write";
}
