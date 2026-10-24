using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.FollowUps.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.FollowUps.Queries;

public sealed class ListFollowUpsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListFollowUpsForPatientQuery, Result<IReadOnlyList<FollowUpDto>>>
{
    public async Task<Result<IReadOnlyList<FollowUpDto>>> Handle(ListFollowUpsForPatientQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.FollowUps.AsNoTracking()
            .Where(f => f.PatientId == request.PatientId)
            .GroupJoin(dbContext.Appointments.AsNoTracking(), f => f.AppointmentId, a => a.Id, (f, a) => new { f, a })
            .SelectMany(x => x.a.DefaultIfEmpty(), (x, a) => new { x.f, Appointment = a })
            .ToListAsync(cancellationToken);

        var followUpIds = rows.Select(r => r.f.Id).ToList();
        var recorded = (await dbContext.OutcomeMeasures.AsNoTracking()
                .Where(m => m.FollowUpId != null && followUpIds.Contains(m.FollowUpId.Value) && m.EnteredInErrorAt == null)
                .Select(m => new { FollowUpId = m.FollowUpId!.Value, m.InstrumentCode })
                .ToListAsync(cancellationToken))
            .GroupBy(m => m.FollowUpId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)[.. g.Select(m => m.InstrumentCode).Distinct()]);

        // Ordered in memory: SQLite (the handler-test provider) cannot order by DateOnly reliably either way.
        var followUps = rows
            .OrderByDescending(r => r.f.RecommendedDate)
            .Select(r => new FollowUpDto(
                r.f.Id, r.f.PatientId, r.f.EncounterId, r.f.SpecialtyItemId, r.f.Specialty, r.f.RecommendedDate,
                r.f.ResponsibleProviderId, r.f.Reason, r.f.Instructions, r.f.AppointmentReference,
                r.f.Status.ToString(), r.f.CompletedAt, r.f.AppointmentId, r.Appointment?.StartAt,
                r.Appointment?.Department, r.Appointment?.Status.ToString(), r.f.RequiredOutcomeInstruments,
                recorded.GetValueOrDefault(r.f.Id) ?? []))
            .ToList();

        return Result.Success<IReadOnlyList<FollowUpDto>>(followUps);
    }
}
