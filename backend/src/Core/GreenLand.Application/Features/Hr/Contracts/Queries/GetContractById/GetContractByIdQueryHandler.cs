using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Contracts.Queries.GetContractById;

public sealed class GetContractByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetContractByIdQuery, Result<ContractDto>>
{
    public async Task<Result<ContractDto>> Handle(GetContractByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from c in dbContext.EmploymentContracts.AsNoTracking()
            where c.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            join p in dbContext.Positions.AsNoTracking() on c.PositionId equals p.Id
            select new ContractDto(
                c.Id, c.ContractNumber, c.EmployeeId,
                e.Name.MiddleName == null ? e.Name.FirstName + " " + e.Name.LastName : e.Name.FirstName + " " + e.Name.MiddleName + " " + e.Name.LastName,
                e.EmployeeNumber, c.PositionId, p.Code, c.ContractType.ToString(), c.Version, c.SupersedesContractId,
                c.RevisionType == null ? null : c.RevisionType.ToString(), c.StartDate, c.EndDate, c.ProbationMonths,
                c.NoticePeriodDays, c.BaseSalary, c.AllowancesTotal, c.WorkHoursPerWeek, c.Currency, c.SalaryStepId, c.Clauses, c.Status.ToString(),
                c.EmployeeSignedAt, c.EmployeeSignedBy, c.HrSignedAt, c.HrSignedBy, c.TerminationDate, c.TerminationReason,
                c.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<ContractDto>(Error.NotFound("Contract.NotFound", $"Contract '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
