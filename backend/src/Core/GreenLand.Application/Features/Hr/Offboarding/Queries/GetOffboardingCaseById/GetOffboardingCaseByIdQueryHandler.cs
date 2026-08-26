using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offboarding.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offboarding.Queries.GetOffboardingCaseById;

public sealed class GetOffboardingCaseByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOffboardingCaseByIdQuery, Result<OffboardingCaseDto>>
{
    public async Task<Result<OffboardingCaseDto>> Handle(GetOffboardingCaseByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from c in dbContext.OffboardingCases.AsNoTracking()
            where c.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            select new OffboardingCaseDto(
                c.Id,
                c.EmployeeId,
                e.Name.FirstName + " " + e.Name.LastName,
                e.EmployeeNumber,
                c.TerminationReason.ToString(),
                c.NoticeDate,
                c.LastWorkingDate,
                c.InitiatedBy,
                c.Status.ToString(),
                c.ExitInterviewCompleted,
                c.ExitInterviewNotes,
                c.ExitInterviewManagerFeedback,
                c.ExitInterviewWorkEnvironmentFeedback,
                c.ExitInterviewCompensationFeedback,
                c.ExitInterviewCareerFeedback,
                c.ExitInterviewRehireRecommended,
                c.KnowledgeTransferCompleted,
                c.KnowledgeTransferNotes,
                c.ExperienceCertificateIssued,
                c.FinalSettlementPayrollRunId,
                c.RehireEligible,
                c.RehireNotes,
                c.ClosureNotes,
                c.ClosedAt,
                c.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        if (dto is null)
            return Result.Failure<OffboardingCaseDto>(Error.NotFound("OffboardingCase.NotFound", $"Offboarding case '{request.Id}' was not found."));

        return Result.Success(dto);
    }
}
