using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Patients.EventHandlers;

public sealed class PatientCreatedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<PatientCreatedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PatientCreatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var patient = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == domainEvent.PatientId)
            .Select(p => new { p.Name.FirstName, p.Name.LastName })
            .FirstOrDefaultAsync(cancellationToken);

        var summary = patient is null
            ? "Patient registered"
            : $"Patient registered: {patient.FirstName} {patient.LastName}";

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.PatientRegistered,
            dateTimeProvider.UtcNow,
            summary,
            nameof(Patient),
            domainEvent.PatientId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
