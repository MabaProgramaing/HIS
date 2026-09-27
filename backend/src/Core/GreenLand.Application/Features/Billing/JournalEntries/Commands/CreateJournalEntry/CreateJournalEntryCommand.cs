using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;

public sealed record CreateJournalEntryLineInput(
    Guid AccountId,
    decimal DebitAmount,
    decimal CreditAmount,
    string CurrencyCode,
    string? Description,
    Guid? CostCenterId = null,
    Guid? ProfitCenterId = null,
    Guid? CompanyId = null,
    Guid? BranchId = null,
    Guid? DepartmentId = null,
    Guid? ProjectId = null,
    Guid? BusinessUnitId = null,
    Guid? EmployeeId = null,
    Guid? SalesChannelId = null,
    Guid? RegionId = null,
    Guid? ContractId = null,
    Guid? CustomDimensionId = null,
    Guid? IntercompanyPartnerId = null);

public sealed record CreateJournalEntryCommand(
    Guid FiscalPeriodId, DateOnly EntryDate, string? Description, IReadOnlyList<CreateJournalEntryLineInput> Lines)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:write";
}
