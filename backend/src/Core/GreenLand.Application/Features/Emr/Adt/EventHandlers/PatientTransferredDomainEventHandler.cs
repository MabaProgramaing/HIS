using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Adt.EventHandlers;

public sealed class PatientTransferredDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<PatientTransferredDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PatientTransferredDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.PatientTransferred,
            dateTimeProvider.UtcNow,
            new TimelineSummary("patientTransferred", $"Patient transferred ({domainEvent.TransferType})", Enums: new Dictionary<string, string?> { ["transferType"] = domainEvent.TransferType.ToString() }),
            nameof(Admission),
            domainEvent.AdmissionId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
