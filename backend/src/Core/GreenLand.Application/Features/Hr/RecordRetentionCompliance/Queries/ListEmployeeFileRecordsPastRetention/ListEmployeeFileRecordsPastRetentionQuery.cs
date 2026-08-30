using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.RecordRetentionCompliance.DTOs;

namespace GreenLand.Application.Features.Hr.RecordRetentionCompliance.Queries.ListEmployeeFileRecordsPastRetention;

public sealed record ListEmployeeFileRecordsPastRetentionQuery
    : IQuery<Result<IReadOnlyList<RetentionComplianceRecordDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:record-retention-policies:read";
}
