using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Numbering;

/// <summary>Resolves the next real, sequential document number for one document type and fiscal
/// year (spec §65-67), lazily creating that year's own <see cref="NumberingSequence"/> row with
/// sensible defaults the first time it's needed rather than requiring an administrator to
/// pre-configure every fiscal year up front. Does not persist anything itself -- the caller adds the
/// returned sequence to the same <c>SaveChangesAsync</c> call that creates the document being
/// numbered, so a document that fails validation and never actually saves also never consumes a
/// number, and a document that does save can never collide with another using the same number (spec
/// §67's own gaps/duplicate-prevention concerns).</summary>
internal static class DocumentNumberGenerator
{
    private const int DefaultPadding = 6;

    private static readonly Dictionary<NumberingDocumentType, string> DefaultPrefixes = new()
    {
        [NumberingDocumentType.SalesInvoice] = "INV",
        [NumberingDocumentType.PurchaseInvoice] = "PINV",
        [NumberingDocumentType.Quotation] = "QT",
        [NumberingDocumentType.SalesOrder] = "SO",
        [NumberingDocumentType.DeliveryNote] = "DN",
        [NumberingDocumentType.SalesReturn] = "SR"
    };

    /// <param name="IsNewSequence">True when this call just created the fiscal year's own sequence
    /// row for the first time -- the caller must <c>Add</c> it (an already-existing row came back
    /// tracked from this same call's own query, so EF already knows to save its mutated
    /// <see cref="NumberingSequence.NextValue"/> without a further <c>Add</c>/<c>Update</c> call).</param>
    public sealed record Resolution(string Number, NumberingSequence Sequence, bool IsNewSequence);

    public static async Task<Result<Resolution>> GenerateNextAsync(
        IApplicationDbContext dbContext, NumberingDocumentType documentType, Guid fiscalYearId, CancellationToken cancellationToken)
    {
        var sequence = await dbContext.BillingNumberingSequences
            .FirstOrDefaultAsync(s => s.DocumentType == documentType && s.FiscalYearId == fiscalYearId, cancellationToken);

        var isNew = sequence is null;

        if (sequence is null)
        {
            var fiscalYear = await dbContext.FiscalYears.AsNoTracking().FirstOrDefaultAsync(y => y.Id == fiscalYearId, cancellationToken);

            if (fiscalYear is null)
                return Result.Failure<Resolution>(Error.Validation("NumberingSequence.InvalidFiscalYear", "The specified fiscal year does not exist."));

            sequence = NumberingSequence.Create(documentType, fiscalYearId, fiscalYear.StartDate.Year.ToString(), DefaultPrefixes[documentType], DefaultPadding);
        }

        var number = sequence.GenerateNext();

        return Result.Success(new Resolution(number, sequence, isNew));
    }

    /// <summary>For documents that carry a date rather than a fiscal period (quotations, orders,
    /// deliveries): numbered in the sequence of the fiscal year the date falls in.</summary>
    public static async Task<Result<Resolution>> GenerateNextForDateAsync(
        IApplicationDbContext dbContext, NumberingDocumentType documentType, DateOnly documentDate, CancellationToken cancellationToken)
    {
        var fiscalYearId = await dbContext.FiscalYears.AsNoTracking()
            .Where(y => y.StartDate <= documentDate && y.EndDate >= documentDate)
            .Select(y => (Guid?)y.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (fiscalYearId is null)
            return Result.Failure<Resolution>(Error.Validation(
                "NumberingSequence.NoFiscalYear", $"No fiscal year covers {documentDate:yyyy-MM-dd}, so the document cannot be numbered."));

        return await GenerateNextAsync(dbContext, documentType, fiscalYearId.Value, cancellationToken);
    }
}
