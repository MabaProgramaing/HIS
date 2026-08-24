using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Allergies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Allergies.Queries.ListAllergiesForPatient;

public sealed class ListAllergiesForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAllergiesForPatientQuery, Result<IReadOnlyList<AllergyDto>>>
{
    public async Task<Result<IReadOnlyList<AllergyDto>>> Handle(ListAllergiesForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Allergies.AsNoTracking().Where(a => a.PatientId == request.PatientId);

        if (request.Status is not null)
            query = query.Where(a => a.Status == request.Status);

        // Ordered client-side after materialization -- EF Core's SQLite provider cannot translate
        // ORDER BY over a DateTimeOffset column (see PROGRESS.md "Known Test Infrastructure Gap");
        // Npgsql handles it fine, but this list is never paginated so client-side ordering costs
        // nothing and keeps the query portable across both providers.
        var allergies = await query.ToListAsync(cancellationToken);

        var dtos = allergies
            .OrderByDescending(a => a.Criticality)
            .ThenByDescending(a => a.RecordedAt)
            .Select(a => new AllergyDto(
                a.Id,
                a.PatientId,
                a.Category.ToString(),
                a.Allergen,
                a.ReactionDescription,
                a.Severity.ToString(),
                a.Criticality.ToString(),
                a.VerificationStatus.ToString(),
                a.Status.ToString(),
                a.OnsetDate,
                a.Notes,
                a.RecordedBy,
                a.RecordedAt))
            .ToList();

        return Result.Success<IReadOnlyList<AllergyDto>>(dtos);
    }
}
