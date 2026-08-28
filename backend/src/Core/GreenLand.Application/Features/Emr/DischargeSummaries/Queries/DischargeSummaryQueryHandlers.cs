using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.DischargeSummaries.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.DischargeSummaries.Queries;

public sealed class ListDischargeSummariesForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDischargeSummariesForPatientQuery, Result<IReadOnlyList<DischargeSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<DischargeSummaryDto>>> Handle(
        ListDischargeSummariesForPatientQuery request, CancellationToken cancellationToken)
    {
        var summaries = await dbContext.DischargeSummaries.AsNoTracking()
            .Where(s => s.PatientId == request.PatientId)
            .OrderByDescending(s => s.Id)
            .Select(s => DischargeSummaryProjection.ToDto(s))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<DischargeSummaryDto>>(summaries);
    }
}

public sealed class GetDischargeSummaryQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetDischargeSummaryQuery, Result<DischargeSummaryDto>>
{
    public async Task<Result<DischargeSummaryDto>> Handle(GetDischargeSummaryQuery request, CancellationToken cancellationToken)
    {
        var summary = await dbContext.DischargeSummaries.AsNoTracking()
            .Where(s => s.Id == request.Id)
            .Select(s => DischargeSummaryProjection.ToDto(s))
            .FirstOrDefaultAsync(cancellationToken);

        return summary is null
            ? Result.Failure<DischargeSummaryDto>(Error.NotFound("DischargeSummary.NotFound", $"Discharge summary '{request.Id}' was not found."))
            : Result.Success(summary);
    }
}

internal static class DischargeSummaryProjection
{
    public static DischargeSummaryDto ToDto(DischargeSummary s) => new(
        s.Id, s.PatientId, s.EncounterId, s.AdmissionId, s.AdmissionReason, s.AdmissionDiagnosisText,
        s.FinalDiagnosisId, s.FinalDiagnosisText, s.RelevantHistory, s.KeyFindings, s.ProceduresSummary,
        s.SurgerySummary, s.LaboratorySummary, s.RadiologySummary, s.HospitalCourse, s.ConditionAtDischarge,
        s.DischargeMedications, s.FollowUpInstructions, s.Diet, s.Activity, s.WarningSigns,
        s.Status.ToString(), s.PreparedBy, s.PreparedAt, s.FinalizedBy, s.FinalizedAt,
                s.SubmittedForReviewAt,
                s.ReviewedAt,
                s.ReturnedForChangesReason,
                s.Amendments);
}
