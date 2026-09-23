using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §65-67 Document Numbering Engine: one row per (document type, fiscal year), each
/// producing real sequential numbers like <c>INV-2026-000001</c> instead of the id-suffix string
/// (<c>$"INV-{date}-{id[^8..]}"</c>) every Billing document-creating handler used before this --
/// spec §65 explicitly rules that out ("don't use an auto-increment-style id as a business document
/// number"). Scoped by fiscal year, not globally continuous, so a new fiscal year naturally resets
/// the sequence (spec §67 "Fiscal year reset") by simply having no row yet -- the first document of
/// that year lazily creates one via <see cref="GreenLand.Application.Features.Billing.Numbering.DocumentNumberGenerator"/>
/// rather than requiring an administrator to pre-configure every year in advance. Concurrency safety
/// ("two simultaneous callers must never get the same number", spec §67) relies on this row's own
/// <see cref="AuditableEntity.RowVersion"/> optimistic-concurrency token, the same DB-level guarantee
/// HR's own <c>NumberingSequence</c> already leans on for the identical problem, rather than a
/// bespoke distributed lock.</summary>
public sealed class NumberingSequence : AuditableEntity
{
    public NumberingDocumentType DocumentType { get; private set; }

    public Guid FiscalYearId { get; private set; }

    /// <summary>A snapshot of the fiscal year's own calendar year at creation time (e.g. "2026"), not
    /// a live join back to <see cref="FiscalYearId"/> every time a number is generated.</summary>
    public string YearLabel { get; private set; } = null!;

    public string Prefix { get; private set; } = null!;

    public int NextValue { get; private set; }

    public int Padding { get; private set; }

    public bool IsActive { get; private set; }

    private NumberingSequence()
    {
    }

    public static NumberingSequence Create(
        NumberingDocumentType documentType, Guid fiscalYearId, string yearLabel, string prefix, int padding, int startingValue = 1)
    {
        if (fiscalYearId == Guid.Empty)
            throw new ArgumentException("Fiscal year is required.", nameof(fiscalYearId));

        if (string.IsNullOrWhiteSpace(yearLabel))
            throw new ArgumentException("Year label is required.", nameof(yearLabel));

        if (string.IsNullOrWhiteSpace(prefix))
            throw new ArgumentException("Prefix is required.", nameof(prefix));

        if (padding is < 1 or > 10)
            throw new ArgumentException("Padding must be between 1 and 10.", nameof(padding));

        if (startingValue < 1)
            throw new ArgumentException("Starting value must be at least 1.", nameof(startingValue));

        return new NumberingSequence
        {
            DocumentType = documentType,
            FiscalYearId = fiscalYearId,
            YearLabel = yearLabel.Trim(),
            Prefix = prefix.Trim().ToUpperInvariant(),
            NextValue = startingValue,
            Padding = padding,
            IsActive = true
        };
    }

    /// <summary>Formats and consumes the next number. The caller persists this same row in the exact
    /// SaveChanges call that also creates the document being numbered, so either both commit
    /// (the number is genuinely used) or neither does (no gap left behind) -- see spec §67's own
    /// "gaps policy" and "cancelled documents" concerns.</summary>
    public string GenerateNext()
    {
        var formatted = $"{Prefix}-{YearLabel}-{NextValue.ToString($"D{Padding}")}";
        NextValue++;

        return formatted;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
