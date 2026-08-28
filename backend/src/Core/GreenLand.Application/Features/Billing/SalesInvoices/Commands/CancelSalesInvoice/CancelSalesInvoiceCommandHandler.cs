using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.CancelSalesInvoice;

public sealed class CancelSalesInvoiceCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CancelSalesInvoiceCommand, Result>
{
    public async Task<Result> Handle(CancelSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SalesInvoice>();

        var invoice = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (invoice is null)
            return Result.Failure(Error.NotFound("SalesInvoice.NotFound", $"Sales invoice '{request.Id}' was not found."));

        try
        {
            invoice.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("SalesInvoice.InvalidTransition", ex.Message));
        }

        repository.Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
