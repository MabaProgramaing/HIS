using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;

public sealed class CreateSalesInvoiceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSalesInvoiceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var drafted = await SalesInvoiceDrafting.DraftAsync(dbContext, request, source: null, cancellationToken);

        if (drafted.IsFailure)
            return Result.Failure<Guid>(drafted.FirstError);

        await SalesInvoiceDrafting.AddAsync(unitOfWork, dbContext, drafted.Value, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(drafted.Value.Invoice.Id);
    }
}
