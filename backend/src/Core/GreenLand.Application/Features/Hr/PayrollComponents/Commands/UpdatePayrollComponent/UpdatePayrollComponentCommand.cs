using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PayrollComponents.Commands.UpdatePayrollComponent;

public sealed record UpdatePayrollComponentCommand(
    Guid Id,
    string Name,
    string? ArabicName,
    PayrollCalculationMethod CalculationMethod,
    PayrollSourceEventType? SourceEventType,
    decimal? RateValue,
    int CalculationOrder,
    bool RequiresManualAmountPerRun,
    Guid? FacilityId,
    EmployeeType? EmployeeType,
    int? MinJobGradeLevel)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-components:write";
}
