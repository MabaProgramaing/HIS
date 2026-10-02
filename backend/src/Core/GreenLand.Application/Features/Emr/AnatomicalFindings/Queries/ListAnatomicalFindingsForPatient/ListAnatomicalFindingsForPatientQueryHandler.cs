using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.AnatomicalFindings.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.AnatomicalFindings.Queries.ListAnatomicalFindingsForPatient;

public sealed class ListAnatomicalFindingsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAnatomicalFindingsForPatientQuery, Result<IReadOnlyList<AnatomicalFindingDto>>>
{
    public async Task<Result<IReadOnlyList<AnatomicalFindingDto>>> Handle(ListAnatomicalFindingsForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AnatomicalFindings.AsNoTracking().Where(f => f.PatientId == request.PatientId);

        if (request.AnatomicalStructureId is not null)
            query = query.Where(f => f.AnatomicalStructureId == request.AnatomicalStructureId);

        if (request.ClinicalStatus is not null)
            query = query.Where(f => f.ClinicalStatus == request.ClinicalStatus);

        var findings = await query
            .Join(dbContext.AnatomicalStructures.AsNoTracking(), f => f.AnatomicalStructureId, s => s.Id, (f, s) => new AnatomicalFindingDto(
                f.Id, f.PatientId, f.EncounterId, f.AnatomicalStructureId, s.DisplayName,
                f.Laterality.ToString(), f.Position, f.Surface, f.Depth,
                f.FindingCategory.ToString(), f.FindingType,
                f.FindingTypeItemId,
                dbContext.ClinicalCatalogItems.Where(item => item.Id == f.FindingTypeItemId)
                    .Select(item => item.NameEn).FirstOrDefault(),
                f.Description,
                f.PainScore, f.Swelling, f.RangeOfMotionItemId,
                dbContext.ClinicalCatalogItems.Where(item => item.Id == f.RangeOfMotionItemId)
                    .Select(item => item.NameEn).FirstOrDefault(),
                f.ClinicianNotes,
                f.Severity.ToString(), f.ClinicalStatus.ToString(), f.VerificationStatus.ToString(),
                f.Code == null ? null : f.Code.System,
                f.Code == null ? null : f.Code.Code,
                f.Code == null ? null : f.Code.Display,
                f.SuspectedDiagnosisId, f.ConfirmedDiagnosisId, f.OnsetDate, f.ResolutionDate, f.Author, f.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AnatomicalFindingDto>>(findings);
    }
}
