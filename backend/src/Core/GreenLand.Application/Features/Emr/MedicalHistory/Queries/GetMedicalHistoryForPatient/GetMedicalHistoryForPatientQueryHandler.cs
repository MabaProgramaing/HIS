using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.MedicalHistory.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicalHistory.Queries.GetMedicalHistoryForPatient;

public sealed class GetMedicalHistoryForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetMedicalHistoryForPatientQuery, Result<MedicalHistoryDto>>
{
    public async Task<Result<MedicalHistoryDto>> Handle(GetMedicalHistoryForPatientQuery request, CancellationToken cancellationToken)
    {
        var pastMedical = await dbContext.PastMedicalHistoryEntries.AsNoTracking()
            .Where(e => e.PatientId == request.PatientId)
            .OrderByDescending(e => e.OnsetDate)
            .Select(e => new PastMedicalHistoryEntryDto(
                e.Id, e.Condition,
                e.Code == null ? null : e.Code.System,
                e.Code == null ? null : e.Code.Code,
                e.Code == null ? null : e.Code.Display,
                e.OnsetDate, e.Notes, e.Status.ToString()))
            .ToListAsync(cancellationToken);

        var family = await dbContext.FamilyHistoryEntries.AsNoTracking()
            .Where(e => e.PatientId == request.PatientId)
            .OrderBy(e => e.Relationship)
            .Select(e => new FamilyHistoryEntryDto(
                e.Id, e.Relationship, e.Condition,
                e.Code == null ? null : e.Code.System,
                e.Code == null ? null : e.Code.Code,
                e.Code == null ? null : e.Code.Display,
                e.AgeOfOnset, e.Notes))
            .ToListAsync(cancellationToken);

        var social = await dbContext.SocialHistoryEntries.AsNoTracking()
            .Where(e => e.PatientId == request.PatientId)
            .OrderByDescending(e => e.RecordedAt)
            .Select(e => new SocialHistoryEntryDto(e.Id, e.Category.ToString(), e.Detail, e.RecordedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new MedicalHistoryDto(pastMedical, family, social));
    }
}
