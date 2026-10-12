using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Customers.Commands.LinkCustomerToPatient;

/// <summary>Marks a customer as one EMR patient's own account so that patient's charges are invoiced to it, or clears
/// the mark with a null patient. A patient has at most one account.</summary>
public sealed record LinkCustomerToPatientCommand(Guid CustomerId, Guid? PatientId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:customers:write";
}
