using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Contracts.Queries.ListContracts;

public sealed class ListContractsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListContractsQuery, Result<PagedResult<ContractDto>>>
{
    public async Task<Result<PagedResult<ContractDto>>> Handle(ListContractsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.EmploymentContracts.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(c => c.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(c => c.Status == request.Status);

        if (request.ContractType is not null)
            query = query.Where(c => c.ContractType == request.ContractType);

        var joined =
            from c in query
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            join p in dbContext.Positions.AsNoTracking() on c.PositionId equals p.Id
            orderby c.CreatedAt descending, c.Id
            select new { c, e, p };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new ContractDto(
                x.c.Id, x.c.ContractNumber, x.c.EmployeeId,
                x.e.Name.MiddleName == null ? x.e.Name.FirstName + " " + x.e.Name.LastName : x.e.Name.FirstName + " " + x.e.Name.MiddleName + " " + x.e.Name.LastName,
                x.e.EmployeeNumber, x.c.PositionId, x.p.Code, x.c.ContractType.ToString(), x.c.Version, x.c.SupersedesContractId,
                x.c.RevisionType == null ? null : x.c.RevisionType.ToString(), x.c.StartDate, x.c.EndDate, x.c.ProbationMonths,
                x.c.NoticePeriodDays, x.c.BaseSalary, x.c.AllowancesTotal, x.c.WorkHoursPerWeek, x.c.Currency, x.c.SalaryStepId, x.c.Clauses, x.c.Status.ToString(),
                x.c.EmployeeSignedAt, x.c.EmployeeSignedBy, x.c.HrSignedAt, x.c.HrSignedBy, x.c.TerminationDate, x.c.TerminationReason,
                x.c.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<ContractDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
