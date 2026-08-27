using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.MedicationAdministrations.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicationAdministrations.Queries;

public sealed class ListMedicationAdministrationsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListMedicationAdministrationsForPatientQuery, Result<IReadOnlyList<MedicationAdministrationDto>>>
{
    public async Task<Result<IReadOnlyList<MedicationAdministrationDto>>> Handle(
        ListMedicationAdministrationsForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.MedicationAdministrations.AsNoTracking().Where(a => a.PatientId == request.PatientId);

        if (request.Status is not null)
            query = query.Where(a => a.Status == request.Status);

        var administrations = await query
            .Select(a => new MedicationAdministrationDto(
                a.Id, a.PatientId, a.MedicationOrderId, a.MedicationName, a.Dose, a.Route,
                a.ScheduledAt, a.AdministeredAt, a.AdministeredBy, a.Status.ToString(),
                a.NotGivenReasonItemId, a.NotGivenReason, a.Notes))
            .ToListAsync(cancellationToken);

        // Ordered in memory: DateTimeOffset ORDER BY is not translatable on the SQLite test provider.
        return Result.Success<IReadOnlyList<MedicationAdministrationDto>>(
            administrations.OrderByDescending(a => a.ScheduledAt).ToList());
    }
}
