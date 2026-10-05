using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Immunizations.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Immunizations.Queries;

public sealed class ListImmunizationsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListImmunizationsForPatientQuery, Result<IReadOnlyList<ImmunizationDto>>>
{
    public async Task<Result<IReadOnlyList<ImmunizationDto>>> Handle(ListImmunizationsForPatientQuery request, CancellationToken cancellationToken)
    {
        var immunizations = await dbContext.Immunizations.AsNoTracking()
            .Where(i => i.PatientId == request.PatientId)
            .Select(i => new ImmunizationDto(
                i.Id, i.PatientId, i.VaccineItemId, i.VaccineName, i.DoseNumber, i.Dose, i.RouteItemId, i.Route,
                i.Site, i.DoseValue, i.DoseUnitItemId, i.SiteItemId, i.AdministeredAt, i.Manufacturer, i.BatchNumber, i.ProviderId, i.NextDoseDueOn, i.Notes))
            .ToListAsync(cancellationToken);

        // Ordered in memory: DateTimeOffset ORDER BY is not translatable on the SQLite test provider.
        return Result.Success<IReadOnlyList<ImmunizationDto>>(
            immunizations.OrderByDescending(i => i.AdministeredAt).ToList());
    }
}
