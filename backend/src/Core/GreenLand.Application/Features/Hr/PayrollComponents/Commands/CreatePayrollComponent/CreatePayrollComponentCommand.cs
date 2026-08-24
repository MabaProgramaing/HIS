using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PayrollComponents.Commands.CreatePayrollComponent;

public sealed record CreatePayrollComponentCommand(
    string Code,
    string Name,
    string? ArabicName,
    PayrollComponentType ComponentType,
    PayrollCalculationMethod CalculationMethod,
    PayrollSourceEventType? SourceEventType,
    decimal? RateValue,
    int CalculationOrder,
    bool RequiresManualAmountPerRun,
    Guid? FacilityId,
    EmployeeType? EmployeeType,
    int? MinJobGradeLevel)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-components:write";
}
