using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Pharmacy.Outpatient;

/// <summary>
/// A reversed dispense gives its fill back to the prescription (spec §13, §28; HIS-083). Without
/// this, a dispense reversed for a counting error would silently cost the patient a refill — and the
/// refill they lost is the one they would have collected next month.
///
/// The fill row itself is deleted rather than kept alongside a "reversed" flag, because the
/// append-only record of what happened is the dispense chain: this table's job is to say how many
/// fills the prescription has left, and a fill that was undone is not one of them.
/// </summary>
public sealed class DispenseReversedOutpatientFillListener(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    ILogger<DispenseReversedOutpatientFillListener> logger)
    : INotificationHandler<DomainEventNotification<DispenseReversedDomainEvent>>
{
    public async Task Handle(
        DomainEventNotification<DispenseReversedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var dispenseId = notification.DomainEvent.DispenseId;

        try
        {
            var fill = await dbContext.OutpatientPrescriptionFills
                .FirstOrDefaultAsync(f => f.DispenseId == dispenseId, cancellationToken);

            if (fill is null)
                return;

            var prescription = await dbContext.OutpatientPrescriptions
                .FirstOrDefaultAsync(p => p.Id == fill.OutpatientPrescriptionId, cancellationToken);

            if (prescription is null)
                return;

            // The prescription's clock goes back to the fill before this one, so the next refill is
            // judged against the supply the patient actually still has.
            var previous = await dbContext.OutpatientPrescriptionFills.AsNoTracking()
                .Where(f => f.OutpatientPrescriptionId == prescription.Id && f.Id != fill.Id)
                .OrderByDescending(f => f.FillNumber)
                .Select(f => (DateTimeOffset?)f.FilledAt)
                .FirstOrDefaultAsync(cancellationToken);

            prescription.ReverseFill(previous);
            dbContext.OutpatientPrescriptionFills.Remove(fill);

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            // The reversal itself has already happened and is on the record; failing to give the
            // fill back must not undo it.
            logger.LogError(ex, "Could not release the outpatient fill for reversed dispense {DispenseId}.", dispenseId);
        }
    }
}
