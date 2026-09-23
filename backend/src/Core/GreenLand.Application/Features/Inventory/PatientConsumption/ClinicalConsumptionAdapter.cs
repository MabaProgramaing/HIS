using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.PatientConsumption.Commands.RecordClinicalConsumption;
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
/// Hands an inbound clinical message to the pipeline (spec §12.2, Appendix B).
///
/// This is the whole inventory-side integration surface: EMR, Pharmacy, OR, and Lab call it, and
/// nothing in this module reaches back into them. The API endpoint sends the command itself; when a
/// real async transport arrives, the transport's consumer calls this adapter, which sends the same
/// command, so the contract does not change and the transport gets the same validation, permission
/// check, transaction and audit row the endpoint gets. The <see cref="NoOpClinicalConsumptionAdapter"/>
/// below proves the shape without touching stock, which is what lets the contract be exercised before
/// any sender exists.
/// </summary>
public interface IClinicalConsumptionAdapter
{
    Task<Result<Guid>> HandleAsync(ClinicalConsumptionMessage message, CancellationToken cancellationToken = default);
}

public sealed class ClinicalConsumptionAdapter(ISender sender) : IClinicalConsumptionAdapter
{
    public Task<Result<Guid>> HandleAsync(ClinicalConsumptionMessage message, CancellationToken cancellationToken = default) =>
        sender.Send(new RecordClinicalConsumptionCommand(message), cancellationToken);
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
