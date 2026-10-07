using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Insurance;
using GreenLand.Application.Features.Billing.PatientBilling;
using GreenLand.Application.Features.Billing.SalesOrders;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.CancelSalesInvoice;

public sealed class CancelSalesInvoiceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CancelSalesInvoiceCommand, Result>
{
    public async Task<Result> Handle(CancelSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.SalesInvoices.Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (invoice is null)
            return Result.Failure(Error.NotFound("SalesInvoice.NotFound", $"Sales invoice '{request.Id}' was not found."));

        try
        {
            invoice.Cancel();
            await SalesOrderInvoicing.HandBackAsync(dbContext, invoice, cancellationToken);
            await VisitCharges.HandBackAsync(dbContext, unitOfWork, invoice.Id, cancellationToken);
            await InsuranceClaims.HandBackAsync(dbContext, unitOfWork, invoice.Id, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("SalesInvoice.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<SalesInvoice>().Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
