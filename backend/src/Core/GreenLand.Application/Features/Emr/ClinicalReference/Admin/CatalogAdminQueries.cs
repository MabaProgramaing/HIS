using FluentValidation;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference.DTOs;

namespace GreenLand.Application.Features.Emr.ClinicalReference.Admin;

public sealed record ListClinicalCatalogsQuery()
    : IQuery<Result<IReadOnlyList<ClinicalCatalogDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

/// <summary>Admin item listing: paged, searchable, inactive rows included (policy §5).</summary>
public sealed record ListClinicalCatalogItemsQuery(Guid CatalogId, string? Search, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<ClinicalCatalogItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

public sealed class ListClinicalCatalogItemsQueryValidator : AbstractValidator<ListClinicalCatalogItemsQuery>
{
    public ListClinicalCatalogItemsQueryValidator()
    {
        RuleFor(x => x.CatalogId).NotEmpty();
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
