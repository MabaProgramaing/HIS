using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offboarding.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offboarding.Queries.ListOffboardingCases;

public sealed class ListOffboardingCasesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOffboardingCasesQuery, Result<PagedResult<OffboardingCaseDto>>>
{
    public async Task<Result<PagedResult<OffboardingCaseDto>>> Handle(ListOffboardingCasesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.OffboardingCases.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(c => c.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(c => c.Status == request.Status);

        var joined =
            from c in query
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            orderby c.CreatedAt descending, c.Id
            select new { c, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new OffboardingCaseDto(
                x.c.Id,
                x.c.EmployeeId,
                x.e.Name.FirstName + " " + x.e.Name.LastName,
                x.e.EmployeeNumber,
                x.c.TerminationReason.ToString(),
                x.c.NoticeDate,
                x.c.LastWorkingDate,
                x.c.InitiatedBy,
                x.c.Status.ToString(),
                x.c.ExitInterviewCompleted,
                x.c.ExitInterviewNotes,
                x.c.ExitInterviewManagerFeedback,
                x.c.ExitInterviewWorkEnvironmentFeedback,
                x.c.ExitInterviewCompensationFeedback,
                x.c.ExitInterviewCareerFeedback,
                x.c.ExitInterviewRehireRecommended,
                x.c.KnowledgeTransferCompleted,
                x.c.KnowledgeTransferNotes,
                x.c.ExperienceCertificateIssued,
                x.c.FinalSettlementPayrollRunId,
                x.c.RehireEligible,
                x.c.RehireNotes,
                x.c.ClosureNotes,
                x.c.ClosedAt,
                x.c.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<OffboardingCaseDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
