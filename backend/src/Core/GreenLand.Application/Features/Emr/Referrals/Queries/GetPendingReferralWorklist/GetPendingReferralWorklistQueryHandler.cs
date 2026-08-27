using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Referrals.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Referrals.Queries.GetPendingReferralWorklist;

/// <summary>
/// Cross-patient worklist of referrals still waiting for a decision, with the patient identity
/// attached. Ordered oldest-first in memory (DateTimeOffset ordering doesn't translate on the
/// SQLite test provider) so the longest-waiting referral is at the top.
/// </summary>
public sealed class GetPendingReferralWorklistQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPendingReferralWorklistQuery, Result<IReadOnlyList<PendingReferralWorklistItemDto>>>
{
    public async Task<Result<IReadOnlyList<PendingReferralWorklistItemDto>>> Handle(
        GetPendingReferralWorklistQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.Referrals.AsNoTracking()
            .Where(referral => referral.Status == ReferralStatus.Pending)
            .Join(
                dbContext.Patients.AsNoTracking(),
                referral => referral.PatientId,
                patient => patient.Id,
                (referral, patient) => new PendingReferralWorklistItemDto(
                    referral.Id,
                    patient.Id,
                    patient.Name.FirstName,
                    patient.Name.LastName,
                    patient.Mrn,
                    referral.Specialty,
                    referral.Reason,
                    referral.Urgency.ToString(),
                    referral.Direction.ToString(),
                    referral.ReferredAt))
            .ToListAsync(cancellationToken);

        var ordered = items
            .OrderBy(item => item.ReferredAt)
            .ToList();

        return Result.Success<IReadOnlyList<PendingReferralWorklistItemDto>>(ordered);
    }
}
