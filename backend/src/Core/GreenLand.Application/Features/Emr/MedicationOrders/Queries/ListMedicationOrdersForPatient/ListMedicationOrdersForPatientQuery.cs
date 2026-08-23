using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.MedicationOrders.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.MedicationOrders.Queries.ListMedicationOrdersForPatient;

public sealed record ListMedicationOrdersForPatientQuery(Guid PatientId, MedicationOrderStatus? Status, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<MedicationOrderDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:medications:read";
}
