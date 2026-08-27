using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.AssignSalespersonToSalesInvoice;

public sealed class AssignSalespersonToSalesInvoiceCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AssignSalespersonToSalesInvoiceCommand, Result>
{
    public async Task<Result> Handle(AssignSalespersonToSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SalesInvoice>();
        var invoice = await repository.GetByIdAsync(request.SalesInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure(Error.NotFound("SalesInvoice.NotFound", $"Sales invoice '{request.SalesInvoiceId}' was not found."));

        if (request.SalespersonId is { } salespersonId)
        {
            var salesperson = await dbContext.Salespeople.AsNoTracking().FirstOrDefaultAsync(s => s.Id == salespersonId, cancellationToken);

            if (salesperson is null || !salesperson.IsActive)
                return Result.Failure(Error.Validation(
                    "SalesInvoice.InvalidSalesperson", $"Salesperson must exist and be active (was {(salesperson is null ? "not found" : salesperson.Code)})."));
        }

        invoice.AssignSalesperson(request.SalespersonId);
        repository.Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
