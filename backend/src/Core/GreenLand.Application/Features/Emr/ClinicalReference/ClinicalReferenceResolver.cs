using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalReference;

/// <summary>
/// Shared resolution of a submitted reference id into its (id, display-name) snapshot pair
/// (policy §7): the id becomes the authoritative relationship, the name the historical snapshot.
/// Rejects ids from the wrong catalog and inactive values (policy §35).
/// </summary>
public static class ClinicalReferenceResolver
{
    public static async Task<Result<string>> ResolveCatalogItemNameAsync(
        IApplicationDbContext dbContext,
        Guid itemId,
        string expectedCatalogCode,
        CancellationToken cancellationToken)
    {
        var name = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => i.Id == itemId && i.IsActive)
            .Join(dbContext.ClinicalCatalogs.AsNoTracking(),
                item => item.CatalogId,
                catalog => catalog.Id,
                (item, catalog) => new { item.NameEn, catalog.Code })
            .Where(x => x.Code == expectedCatalogCode)
            .Select(x => x.NameEn)
            .FirstOrDefaultAsync(cancellationToken);

        return name is null
            ? Result.Failure<string>(Error.Validation(
                "ClinicalReference.InvalidItem",
                $"The selected value is not an active item of the '{expectedCatalogCode}' catalog."))
            : Result.Success(name);
    }

    /// <summary>
    /// Resolves a DiagnosisDefinition into the ClinicalCode terminology snapshot the diagnosis-
    /// shaped entities embed (system/code/display/version captured at recording time, spec §72).
    /// </summary>
    public static async Task<Result<ClinicalCode>> ResolveDiagnosisCodeAsync(
        IApplicationDbContext dbContext,
        Guid diagnosisDefinitionId,
        CancellationToken cancellationToken)
    {
        var definition = await dbContext.DiagnosisDefinitions.AsNoTracking()
            .Where(d => d.Id == diagnosisDefinitionId && d.IsActive)
            .Select(d => new { d.Code, d.NameEn, d.StandardCode, d.CodingSystem, d.CodingSystemVersion })
            .FirstOrDefaultAsync(cancellationToken);

        if (definition is null)
            return Result.Failure<ClinicalCode>(Error.Validation(
                "ClinicalReference.InvalidDiagnosis", "The selected diagnosis is not an active catalog entry."));

        return Result.Success(ClinicalCode.Create(
            definition.CodingSystem ?? "local",
            definition.StandardCode ?? definition.Code,
            definition.NameEn,
            definition.CodingSystemVersion));
    }
}
