using FluentValidation;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference.DTOs;

namespace GreenLand.Application.Features.Emr.ClinicalReference.Queries.SearchClinicalLookup;

/// <summary>
/// The generic-catalog autocomplete (policy §3/§39): server-side search over code, English and
/// Arabic names, synonyms and standard code; active + effective items only.
/// </summary>
public sealed record SearchClinicalCatalogItemsQuery(string CatalogCode, string? Search, int Limit)
    : IQuery<Result<IReadOnlyList<ClinicalLookupItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

public sealed class SearchClinicalCatalogItemsQueryValidator : AbstractValidator<SearchClinicalCatalogItemsQuery>
{
    public SearchClinicalCatalogItemsQueryValidator()
    {
        RuleFor(x => x.CatalogCode).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}
