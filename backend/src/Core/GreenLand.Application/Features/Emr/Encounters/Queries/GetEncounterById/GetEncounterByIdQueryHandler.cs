using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Encounters.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Encounters.Queries.GetEncounterById;

public sealed class GetEncounterByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetEncounterByIdQuery, Result<EncounterDto>>
{
    public async Task<Result<EncounterDto>> Handle(GetEncounterByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.Encounters
            .AsNoTracking()
            .Where(e => e.Id == request.Id)
            .Select(e => new EncounterDto(
                e.Id,
                e.PatientId,
                e.EncounterType.ToString(),
                e.Status.ToString(),
                e.Reason,
                e.ChiefComplaint,
                e.StartedAt,
                e.EndedAt,
                e.Facility,
                e.Department,
                e.FacilityItemId,
                e.DepartmentItemId,
                dbContext.ClinicalCatalogItems.Where(i => i.Id == e.DepartmentItemId).Select(i => i.NameEn).FirstOrDefault(),
                e.ProviderId,
                null,
                e.Location,
                e.Disposition == null ? null : e.Disposition.ToString(),
                e.DispositionNotes,
                e.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<EncounterDto>(Error.NotFound("Encounter.NotFound", $"Encounter '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
