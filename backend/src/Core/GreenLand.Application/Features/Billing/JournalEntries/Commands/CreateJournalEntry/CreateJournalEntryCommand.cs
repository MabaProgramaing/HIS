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

/// <param name="SourceType">What produced this entry, e.g. <c>"inventory"</c> — optional, and null for a
/// hand-written entry. <c>JournalEntry</c> has carried <c>SourceType</c>/<c>SourceId</c> all along and
/// nothing passed them, so every automated posting was indistinguishable from a manual one (HIS-156).</param>
/// <param name="SourceId">The id of the thing that produced it — for inventory, the integration event id,
/// which is what makes "was this movement journalled?" answerable without storing a second copy of the
/// answer.</param>
public sealed record CreateJournalEntryCommand(
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string? Description,
    IReadOnlyList<CreateJournalEntryLineInput> Lines,
    string? SourceType = null,
    Guid? SourceId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:write";
}
