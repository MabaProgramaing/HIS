using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Inventory.PatientConsumption;

/// <summary>
/// The shape a clinical system sends when it reports consumption (spec §12.2, §13.2). Deliberately
/// primitive-typed and flat: this is a wire contract, and coupling it to internal command types would
/// make every internal refactor a breaking change for EMR, Pharmacy, and OR.
/// </summary>
public sealed record ClinicalConsumptionMessage(
    string MessageId,
    string SourceSystem,
    Guid ItemId,
    decimal Quantity,
    Guid SourceWarehouseId,
    DateTimeOffset ConsumedAt,
    Guid? StockLotId = null,
    Guid? StockSerialId = null,
    Guid? PatientId = null,
    Guid? EncounterId = null,
    Guid? AdmissionId = null,
    Guid? ProcedureId = null,
    Guid? DepartmentId = null,
    Guid? OrderingProviderId = null,
    Guid? ConfirmedByActorId = null,
    string? CostCenterReference = null,
    string? ReferenceNumber = null,
    string? CorrelationId = null);

/// <summary>
/// Translates an inbound clinical message into the inventory command that applies it (spec §12.2,
/// Appendix B).
///
/// This is the whole inventory-side integration surface: EMR, Pharmacy, OR, and Lab call it, and
/// nothing in this module reaches back into them. Today it is invoked directly by the API endpoint;
/// when a real async transport arrives, the transport's consumer calls this same adapter, so the
/// contract does not change. The <see cref="NoOpClinicalConsumptionAdapter"/> below proves the shape
/// without touching stock, which is what lets the contract be exercised before any sender exists.
/// </summary>
public interface IClinicalConsumptionAdapter
{
    Task<Result<Guid>> HandleAsync(ClinicalConsumptionMessage message, CancellationToken cancellationToken = default);
}

public sealed class ClinicalConsumptionAdapter(ISender sender, ILogger<ClinicalConsumptionAdapter> logger)
    : IClinicalConsumptionAdapter
{
    public async Task<Result<Guid>> HandleAsync(
        ClinicalConsumptionMessage message, CancellationToken cancellationToken = default)
    {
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
        var isPharmacy = string.Equals(message.SourceSystem, "pharmacy", StringComparison.OrdinalIgnoreCase);

        var result = isPharmacy
            ? await sender.Send(new RecordPharmacyDispenseConsumptionCommand(message.MessageId, input), cancellationToken)
            : await sender.Send(
                new RecordPatientConsumptionCommand(message.MessageId, input, ResolveSource(message.SourceSystem)),
                cancellationToken);

        if (result.IsFailure)
        {
            logger.LogWarning(
                "Clinical consumption message {MessageId} from {SourceSystem} was rejected: {Error}",
                message.MessageId, message.SourceSystem, result.FirstError.Message);
        }

        return result;
    }

    private static Domain.Entities.Inventory.ConsumptionSource ResolveSource(string sourceSystem) =>
        sourceSystem?.ToLowerInvariant() switch
        {
            "or" or "theatre" or "operatingroom" => Domain.Entities.Inventory.ConsumptionSource.OperatingRoom,
            "lab" or "laboratory" => Domain.Entities.Inventory.ConsumptionSource.Laboratory,
            "pharmacy" => Domain.Entities.Inventory.ConsumptionSource.Pharmacy,
            _ => Domain.Entities.Inventory.ConsumptionSource.Emr,
        };
}

/// <summary>
/// A no-op adapter that validates the message and records nothing (spec Appendix B — "test adapter
/// simulates"). It exists so the contract can be exercised end to end before a real sender is
/// connected: a caller can prove its payload is well-formed and its idempotency key is being read,
/// without a live message deducting stock in an environment nobody meant it to.
/// </summary>
public sealed class NoOpClinicalConsumptionAdapter(ILogger<NoOpClinicalConsumptionAdapter> logger)
    : IClinicalConsumptionAdapter
{
    public Task<Result<Guid>> HandleAsync(
        ClinicalConsumptionMessage message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(message.MessageId))
        {
            return Task.FromResult(Result.Failure<Guid>(Error.Validation(
                "ClinicalConsumption.MissingMessageId", "An inbound message needs an id for idempotency.")));
        }

        if (message.Quantity <= 0)
        {
            return Task.FromResult(Result.Failure<Guid>(Error.Validation(
                "ClinicalConsumption.InvalidQuantity", "Consumed quantity must be positive.")));
        }

        logger.LogInformation(
            "No-op adapter accepted clinical consumption message {MessageId} from {SourceSystem}; no stock was deducted.",
            message.MessageId, message.SourceSystem);

        return Task.FromResult(Result.Success(Guid.Empty));
    }
}
