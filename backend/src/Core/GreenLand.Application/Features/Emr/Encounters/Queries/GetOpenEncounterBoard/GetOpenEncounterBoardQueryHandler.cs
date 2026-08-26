using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Encounters.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Encounters.Queries.GetOpenEncounterBoard;

/// <summary>
/// Cross-patient board of encounters currently in progress, with the patient identity attached —
/// who is in the house right now. Ordered oldest-first in memory (DateTimeOffset ordering doesn't
/// translate on the SQLite test provider) so the longest-open encounter is at the top.
/// </summary>
public sealed class GetOpenEncounterBoardQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOpenEncounterBoardQuery, Result<IReadOnlyList<OpenEncounterBoardItemDto>>>
{
    public async Task<Result<IReadOnlyList<OpenEncounterBoardItemDto>>> Handle(
        GetOpenEncounterBoardQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.Encounters.AsNoTracking()
            .Where(encounter => encounter.Status == EncounterStatus.InProgress)
            .Join(
                dbContext.Patients.AsNoTracking(),
                encounter => encounter.PatientId,
                patient => patient.Id,
                (encounter, patient) => new OpenEncounterBoardItemDto(
                    encounter.Id,
                    patient.Id,
                    patient.Name.FirstName,
                    patient.Name.LastName,
                    patient.Mrn,
                    encounter.EncounterType.ToString(),
                    encounter.Reason,
                    encounter.Facility,
                    encounter.StartedAt))
            .ToListAsync(cancellationToken);

        var ordered = items
            .OrderBy(item => item.StartedAt)
            .ToList();

        return Result.Success<IReadOnlyList<OpenEncounterBoardItemDto>>(ordered);
    }
}
