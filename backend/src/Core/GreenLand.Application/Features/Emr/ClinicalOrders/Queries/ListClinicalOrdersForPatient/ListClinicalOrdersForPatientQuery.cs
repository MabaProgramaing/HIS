using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalOrders.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.Queries.ListClinicalOrdersForPatient;

public sealed record ListClinicalOrdersForPatientQuery(Guid PatientId, OrderType? OrderType, OrderStatus? Status, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<ClinicalOrderDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:orders:read";
}
