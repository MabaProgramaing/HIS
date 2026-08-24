using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Queries.GetDisciplinaryCaseById;

public sealed class GetDisciplinaryCaseByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetDisciplinaryCaseByIdQuery, Result<DisciplinaryCaseDto>>
{
    public async Task<Result<DisciplinaryCaseDto>> Handle(GetDisciplinaryCaseByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from c in dbContext.DisciplinaryCases.AsNoTracking()
            where c.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            join i in dbContext.Employees.AsNoTracking() on c.InvestigatorId equals i.Id into investigatorJoin
            from i in investigatorJoin.DefaultIfEmpty()
            select new DisciplinaryCaseDto(
                c.Id,
                c.EmployeeId,
                e.Name.FirstName + " " + e.Name.LastName,
                e.EmployeeNumber,
                c.ReportedBy,
                c.IncidentDate,
                c.Description,
                c.Severity.ToString(),
                c.InvestigatorId,
                i == null ? null : i.Name.FirstName + " " + i.Name.LastName,
                c.Status.ToString(),
                c.HearingDate,
                c.HearingNotes,
                c.DecisionSummary,
                c.DecisionDate,
                c.ClosedAt,
                c.ClosureNotes,
                c.CreatedAt)
            ).FirstOrDefaultAsync(cancellationToken);

        if (dto is null)
            return Result.Failure<DisciplinaryCaseDto>(Error.NotFound("DisciplinaryCase.NotFound", $"Disciplinary case '{request.Id}' was not found."));

        return Result.Success(dto);
    }
}
