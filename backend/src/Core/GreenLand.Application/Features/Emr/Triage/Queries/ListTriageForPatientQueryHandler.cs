using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Triage.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Triage.Queries;

public sealed class ListTriageForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListTriageForPatientQuery, Result<IReadOnlyList<TriageAssessmentDto>>>
{
    public async Task<Result<IReadOnlyList<TriageAssessmentDto>>> Handle(ListTriageForPatientQuery request, CancellationToken cancellationToken)
    {
        var assessments = await dbContext.TriageAssessments.AsNoTracking()
            .Where(t => t.PatientId == request.PatientId)
            .OrderByDescending(t => t.Id)
            .Select(t => new TriageAssessmentDto(
                t.Id, t.PatientId, t.EncounterId, t.AcuityLevel, t.PresentingComplaintItemId, t.PresentingComplaint,
                t.PainScore, t.ConsciousnessLevelItemId, t.ConsciousnessLevel, t.ImmediateRisks,
                t.IsolationRequired, t.IsolationReason, t.VitalSignsId, t.TriagedBy, t.TriagedAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<TriageAssessmentDto>>(assessments);
    }
}
