using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Queries.GetJournalEntryById;

public sealed class GetJournalEntryByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetJournalEntryByIdQuery, Result<JournalEntryDto>>
{
    public async Task<Result<JournalEntryDto>> Handle(GetJournalEntryByIdQuery request, CancellationToken cancellationToken)
    {
        var entry = await dbContext.JournalEntries.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (entry is null)
            return Result.Failure<JournalEntryDto>(Error.NotFound("JournalEntry.NotFound", $"Journal entry '{request.Id}' was not found."));

        var lineEntities = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => l.JournalEntryId == request.Id)
            .ToListAsync(cancellationToken);

        var accountIds = lineEntities.Select(l => l.AccountId).Distinct().ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => (a.Code, a.Name), cancellationToken);

        var costCenterIds = lineEntities.Where(l => l.CostCenterId is not null).Select(l => l.CostCenterId!.Value).Distinct().ToList();
        var costCentersById = await dbContext.BillingCostCenters.AsNoTracking()
            .Where(c => costCenterIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);

        var profitCenterIds = lineEntities.Where(l => l.ProfitCenterId is not null).Select(l => l.ProfitCenterId!.Value).Distinct().ToList();
        var profitCentersById = await dbContext.ProfitCenters.AsNoTracking()
            .Where(p => profitCenterIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Code, cancellationToken);

        // The other ten spec §7 dimensions -- same lookup-by-id pattern as Cost/Profit Center above.
        var companyIds = lineEntities.Where(l => l.CompanyId is not null).Select(l => l.CompanyId!.Value)
            .Concat(lineEntities.Where(l => l.IntercompanyPartnerId is not null).Select(l => l.IntercompanyPartnerId!.Value))
            .Distinct().ToList();
        var companiesById = await dbContext.Companies.AsNoTracking().Where(x => companyIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code, cancellationToken);

        var branchIds = lineEntities.Where(l => l.BranchId is not null).Select(l => l.BranchId!.Value).Distinct().ToList();
        var branchesById = await dbContext.Branches.AsNoTracking().Where(x => branchIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code, cancellationToken);

        var departmentIds = lineEntities.Where(l => l.DepartmentId is not null).Select(l => l.DepartmentId!.Value).Distinct().ToList();
        var departmentsById = await dbContext.Departments.AsNoTracking().Where(x => departmentIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code, cancellationToken);

        var projectIds = lineEntities.Where(l => l.ProjectId is not null).Select(l => l.ProjectId!.Value).Distinct().ToList();
        var projectsById = await dbContext.Projects.AsNoTracking().Where(x => projectIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code, cancellationToken);

        var businessUnitIds = lineEntities.Where(l => l.BusinessUnitId is not null).Select(l => l.BusinessUnitId!.Value).Distinct().ToList();
        var businessUnitsById = await dbContext.BusinessUnits.AsNoTracking().Where(x => businessUnitIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code, cancellationToken);

        var employeeIds = lineEntities.Where(l => l.EmployeeId is not null).Select(l => l.EmployeeId!.Value).Distinct().ToList();
        var employeesById = await dbContext.BillingEmployees.AsNoTracking().Where(x => employeeIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code, cancellationToken);

        var salesChannelIds = lineEntities.Where(l => l.SalesChannelId is not null).Select(l => l.SalesChannelId!.Value).Distinct().ToList();
        var salesChannelsById = await dbContext.SalesChannels.AsNoTracking().Where(x => salesChannelIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code, cancellationToken);

        var regionIds = lineEntities.Where(l => l.RegionId is not null).Select(l => l.RegionId!.Value).Distinct().ToList();
        var regionsById = await dbContext.Regions.AsNoTracking().Where(x => regionIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code, cancellationToken);

        var contractIds = lineEntities.Where(l => l.ContractId is not null).Select(l => l.ContractId!.Value).Distinct().ToList();
        var contractsById = await dbContext.Contracts.AsNoTracking().Where(x => contractIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code, cancellationToken);

        var customDimensionIds = lineEntities.Where(l => l.CustomDimensionId is not null).Select(l => l.CustomDimensionId!.Value).Distinct().ToList();
        var customDimensionsById = await dbContext.CustomDimensions.AsNoTracking().Where(x => customDimensionIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code, cancellationToken);

        var lines = lineEntities.Select(l => new JournalEntryLineDto(
            l.Id, l.AccountId, accountsById[l.AccountId].Code, accountsById[l.AccountId].Name, l.Description, l.CurrencyCode, l.ExchangeRate,
            l.DebitAmount, l.CreditAmount, l.BaseCurrencyDebitAmount, l.BaseCurrencyCreditAmount,
            l.CostCenterId, l.CostCenterId is null ? null : costCentersById[l.CostCenterId.Value],
            l.ProfitCenterId, l.ProfitCenterId is null ? null : profitCentersById[l.ProfitCenterId.Value],
            l.CompanyId, l.CompanyId is null ? null : companiesById[l.CompanyId.Value],
            l.BranchId, l.BranchId is null ? null : branchesById[l.BranchId.Value],
            l.DepartmentId, l.DepartmentId is null ? null : departmentsById[l.DepartmentId.Value],
            l.ProjectId, l.ProjectId is null ? null : projectsById[l.ProjectId.Value],
            l.BusinessUnitId, l.BusinessUnitId is null ? null : businessUnitsById[l.BusinessUnitId.Value],
            l.EmployeeId, l.EmployeeId is null ? null : employeesById[l.EmployeeId.Value],
            l.SalesChannelId, l.SalesChannelId is null ? null : salesChannelsById[l.SalesChannelId.Value],
            l.RegionId, l.RegionId is null ? null : regionsById[l.RegionId.Value],
            l.ContractId, l.ContractId is null ? null : contractsById[l.ContractId.Value],
            l.CustomDimensionId, l.CustomDimensionId is null ? null : customDimensionsById[l.CustomDimensionId.Value],
            l.IntercompanyPartnerId, l.IntercompanyPartnerId is null ? null : companiesById[l.IntercompanyPartnerId.Value]))
            .ToList();

        var dto = new JournalEntryDto(
            entry.Id, entry.Number, entry.FiscalPeriodId, entry.EntryDate, entry.Description, entry.Status,
            entry.SourceType, entry.SourceId, entry.ReversalOfJournalEntryId, entry.ReversedByJournalEntryId,
            entry.PostedAt, lines);

        return Result.Success(dto);
    }
}
