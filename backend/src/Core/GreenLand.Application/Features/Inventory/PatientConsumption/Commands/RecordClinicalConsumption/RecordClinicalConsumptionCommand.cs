using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Inventory.PatientConsumption.Commands.RecordClinicalConsumption;

/// <summary>
/// The inbound clinical message as a pipeline request. The endpoint used to hand the message to the
/// adapter directly, which sent one of two inner commands: those were gated and audited, but the
/// message itself -- its id, its source system, its quantity -- was checked by hand inside each
/// handler, and the endpoint answered outside the pipeline's exception, logging and transaction
/// behaviours. Now the message is validated once, gated once, audited once, and the two inner
/// handlers run inside the one transaction this command opens.
/// </summary>
public sealed record RecordClinicalConsumptionCommand(ClinicalConsumptionMessage Message)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:integration:consume";

    public string EntityName => "PatientConsumption";
}

/// <summary>
/// Routes the message to the path its source system takes. The inner handlers are invoked directly
/// rather than re-sent: a nested <c>Send</c> would try to open a second transaction inside the one
/// the pipeline already holds for this command (the HIS-016 pattern).
/// </summary>
public sealed class RecordClinicalConsumptionCommandHandler(
    IRequestHandler<RecordPatientConsumptionCommand, Result<Guid>> clinical,
    IRequestHandler<RecordPharmacyDispenseConsumptionCommand, Result<Guid>> pharmacy,
    ILogger<RecordClinicalConsumptionCommandHandler> logger)
    : IRequestHandler<RecordClinicalConsumptionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordClinicalConsumptionCommand request, CancellationToken cancellationToken)
    {
        var message = request.Message;

        var input = new RecordConsumptionInput(
            message.ItemId,
            message.Quantity,
            message.SourceWarehouseId,
            message.ConsumedAt,
            message.StockLotId,
            message.StockSerialId,
            message.ConfirmedByActorId,
            message.PatientId,
            message.EncounterId,
            message.AdmissionId,
            message.ProcedureId,
            message.DepartmentId,
            message.OrderingProviderId,
            message.CostCenterReference,
            message.ReferenceNumber,
            message.CorrelationId ?? message.MessageId);

        // Pharmacy dispenses take the stricter path: the batch is checked against recall and expiry
        // before anything is deducted (spec §13.2).
        var source = ResolveSource(message.SourceSystem);

        var result = source == ConsumptionSource.Pharmacy
            ? await pharmacy.Handle(new RecordPharmacyDispenseConsumptionCommand(message.MessageId, input), cancellationToken)
            : await clinical.Handle(new RecordPatientConsumptionCommand(message.MessageId, input, source), cancellationToken);

        if (result.IsFailure)
        {
            logger.LogWarning(
                "Clinical consumption message {MessageId} from {SourceSystem} was rejected: {Error}",
                message.MessageId, message.SourceSystem, result.FirstError.Message);
        }

        return result;
    }

    /// <summary>The names a clinical system may call itself; anything unrecognised is treated as the EMR.</summary>
    public static ConsumptionSource ResolveSource(string sourceSystem) =>
        sourceSystem?.ToLowerInvariant() switch
        {
            "or" or "theatre" or "operatingroom" => ConsumptionSource.OperatingRoom,
            "lab" or "laboratory" => ConsumptionSource.Laboratory,
            "pharmacy" => ConsumptionSource.Pharmacy,
            _ => ConsumptionSource.Emr,
        };
}
