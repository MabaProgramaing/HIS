using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Consultations.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Consultations.Queries.ListConsultationsForPatient;

/// <summary>
/// Orders/filters at the DB level by CreatedAt (DateTimeOffset) -- correct for Postgres, not
/// unit-testable under the SQLite fixture (see PROGRESS.md "Known Test Infrastructure Gap").
/// </summary>
public sealed class ListConsultationsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListConsultationsForPatientQuery, Result<CursorPagedResult<ConsultationDto>>>
{
    public async Task<Result<CursorPagedResult<ConsultationDto>>> Handle(ListConsultationsForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Consultations.AsNoTracking().Where(c => c.PatientId == request.PatientId);

        if (request.Status is not null)
            query = query.Where(c => c.Status == request.Status);

        if (request.AfterId is not null)
        {
            var afterConsultation = await dbContext.Consultations.AsNoTracking()
                .Where(c => c.Id == request.AfterId)
                .Select(c => new { c.CreatedAt, c.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterConsultation is not null)
            {
                query = query.Where(c => c.CreatedAt < afterConsultation.CreatedAt
                    || (c.CreatedAt == afterConsultation.CreatedAt && c.Id.CompareTo(afterConsultation.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var consultations = await query
            .OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id)
            .Take(pageSize + 1)
            .Select(c => new ConsultationDto(
                c.Id, c.PatientId, c.EncounterId, c.ReferralId, c.RequestingProviderId, c.RequestedSpecialty, c.ClinicalQuestion,
                c.Priority.ToString(), c.ConsultantId, c.Response, c.Recommendations, c.FollowUpInstructions, c.Status.ToString(),
                c.RequestedAt, c.RespondedAt, c.CreatedAt, c.RequestedSpecialtyItemId, c.DeclineCancelReasonItemId))
            .ToListAsync(cancellationToken);

        var hasMore = consultations.Count > pageSize;
        var pageItems = hasMore ? consultations.Take(pageSize).ToList() : consultations;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<ConsultationDto>(pageItems, nextCursor));
    }
}
