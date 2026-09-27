using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.OverridePurchaseInvoiceMatch;

public sealed class OverridePurchaseInvoiceMatchCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<OverridePurchaseInvoiceMatchCommand, Result>
{
    public async Task<Result> Handle(OverridePurchaseInvoiceMatchCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PurchaseInvoice>();
        var invoice = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (invoice is null)
            return Result.Failure(Error.NotFound("PurchaseInvoice.NotFound", $"Purchase invoice '{request.Id}' was not found."));

        if (invoice.Status != PurchaseInvoiceStatus.Draft)
        {
            return Result.Failure(Error.Conflict(
                "PurchaseInvoice.InvalidTransition", $"Cannot override the match on an invoice in {invoice.Status} status -- it must still be Draft."));
        }

        if (invoice.PurchaseInvoiceReferenceId is not { } referenceId)
        {
            return Result.Failure(Error.Conflict(
                "PurchaseInvoice.NotLinked", "The invoice is not linked to a goods receipt, so there is no match to override."));
        }

        if (currentUser.Username is not { } username)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "Authentication is required."));

        // Segregation of duties (spec §103): whoever keyed the invoice cannot also be the one who waves
        // through the variance on it.
        if (string.Equals(invoice.CreatedBy, username, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(Error.Forbidden(
                "PurchaseInvoice.OverrideBySameUser", "The person who created the invoice cannot also override its match variance."));
        }

        var reference = await dbContext.PurchaseInvoiceReferences.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == referenceId, cancellationToken);

        // The line-by-line comparison needs the lines; the repository loads the header only.
        await dbContext.PurchaseInvoices.Include(i => i.Lines).FirstAsync(i => i.Id == invoice.Id, cancellationToken);

        var assessment = PurchaseMatchPolicy.Evaluate(
            invoice, reference, await PurchaseMatchPolicy.ReceiptLinesAsync(dbContext, reference, cancellationToken));

        if (assessment.Outcome is PurchaseMatchOutcome.Clean)
            return Result.Failure(Error.Conflict("PurchaseInvoice.NoVariance", "The three-way match is clean; there is nothing to override."));

        if (assessment.Outcome is PurchaseMatchOutcome.Overridden)
            return Result.Failure(Error.Conflict("PurchaseInvoice.AlreadyOverridden", "The match variance on this invoice has already been overridden."));

        invoice.OverrideMatch(request.Reason, username, dateTimeProvider.UtcNow);

        repository.Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
