using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CancelPurchaseInvoice;

public sealed class CancelPurchaseInvoiceCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CancelPurchaseInvoiceCommand, Result>
{
    public async Task<Result> Handle(CancelPurchaseInvoiceCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PurchaseInvoice>();

        var invoice = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (invoice is null)
            return Result.Failure(Error.NotFound("PurchaseInvoice.NotFound", $"Purchase invoice '{request.Id}' was not found."));

        try
        {
            invoice.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("PurchaseInvoice.InvalidTransition", ex.Message));
        }

        repository.Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
