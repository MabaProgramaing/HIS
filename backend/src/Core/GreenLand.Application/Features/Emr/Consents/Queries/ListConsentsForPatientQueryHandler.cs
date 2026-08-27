using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Consents.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Consents.Queries;

public sealed class ListConsentsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListConsentsForPatientQuery, Result<IReadOnlyList<PatientConsentDto>>>
{
    public async Task<Result<IReadOnlyList<PatientConsentDto>>> Handle(ListConsentsForPatientQuery request, CancellationToken cancellationToken)
    {
        var consents = await dbContext.PatientConsents.AsNoTracking()
            .Where(c => c.PatientId == request.PatientId)
            .Select(c => new PatientConsentDto(
                c.Id, c.PatientId, c.EncounterId, c.ConsentTypeItemId, c.ConsentTypeName, c.GivenBy.ToString(),
                c.GuardianName, c.ConsentedAt, c.Version, c.ProviderId, c.WitnessName, c.SignatureReference,
                c.Status.ToString(), c.WithdrawnAt, c.Notes))
            .ToListAsync(cancellationToken);

        // Ordered in memory: DateTimeOffset ORDER BY is not translatable on the SQLite test provider.
        return Result.Success<IReadOnlyList<PatientConsentDto>>(
            consents.OrderByDescending(c => c.ConsentedAt).ToList());
    }
}
