using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierProcurementStatus;

/// <summary>Approves, holds or blacklists a supplier (spec §122). Separate from write access to the supplier record.</summary>
public sealed record SetSupplierProcurementStatusCommand(Guid Id, SupplierProcurementStatus Status, string? Reason)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:suppliers:set-status";
}
