using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Referrals.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Referrals.Queries.ListReferralsForPatient;

/// <summary>
/// Orders/filters at the DB level by CreatedAt (DateTimeOffset) -- correct for Postgres, not
/// unit-testable under the SQLite fixture (see PROGRESS.md "Known Test Infrastructure Gap").
/// </summary>
public sealed class ListReferralsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListReferralsForPatientQuery, Result<CursorPagedResult<ReferralDto>>>
{
    public async Task<Result<CursorPagedResult<ReferralDto>>> Handle(ListReferralsForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Referrals.AsNoTracking().Where(r => r.PatientId == request.PatientId);

        if (request.Status is not null)
            query = query.Where(r => r.Status == request.Status);

        if (request.AfterId is not null)
        {
            var afterReferral = await dbContext.Referrals.AsNoTracking()
                .Where(r => r.Id == request.AfterId)
                .Select(r => new { r.CreatedAt, r.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterReferral is not null)
            {
                query = query.Where(r => r.CreatedAt < afterReferral.CreatedAt
                    || (r.CreatedAt == afterReferral.CreatedAt && r.Id.CompareTo(afterReferral.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var referrals = await query
            .OrderByDescending(r => r.CreatedAt).ThenBy(r => r.Id)
            .Take(pageSize + 1)
            .Select(r => new ReferralDto(
                r.Id, r.PatientId, r.EncounterId, r.ReferringProviderId, r.ReceivingProviderId, r.Specialty, r.Reason,
                r.Urgency.ToString(), r.DiagnosisId, r.SupportingNotes, r.ReferralType.ToString(), r.Direction.ToString(),
                r.Status.ToString(), r.Outcome, r.ReferredAt, r.CreatedAt,
                r.SpecialtyItemId, r.ReasonItemId, r.OutcomeReasonItemId))
            .ToListAsync(cancellationToken);

        var hasMore = referrals.Count > pageSize;
        var pageItems = hasMore ? referrals.Take(pageSize).ToList() : referrals;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<ReferralDto>(pageItems, nextCursor));
    }
}
