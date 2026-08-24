using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.PregnancyRecords.DTOs;

namespace GreenLand.Application.Features.Emr.PregnancyRecords.Queries.ListPregnancyRecordsForPatient;

public sealed record ListPregnancyRecordsForPatientQuery(Guid PatientId) : IQuery<Result<IReadOnlyList<PregnancyRecordDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:pregnancy:read";
}
