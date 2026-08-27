using FluentValidation;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference.DTOs;

namespace GreenLand.Application.Features.Emr.ClinicalReference.Queries.SearchClinicalLookup;

// The five dedicated-definition autocompletes share one shape: server-side search over
// code/name/synonyms/standard code, active records only, bounded page (policy §3/§39).

public sealed record SearchDiagnosisDefinitionsQuery(string? Search, int Limit)
    : IQuery<Result<IReadOnlyList<ClinicalLookupItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

public sealed record SearchMedicationDefinitionsQuery(string? Search, int Limit)
    : IQuery<Result<IReadOnlyList<ClinicalLookupItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

public sealed record SearchProcedureDefinitionsQuery(string? Search, int Limit)
    : IQuery<Result<IReadOnlyList<ClinicalLookupItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

public sealed record SearchLabTestDefinitionsQuery(string? Search, int Limit)
    : IQuery<Result<IReadOnlyList<ClinicalLookupItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

public sealed record SearchRadiologyStudyDefinitionsQuery(string? Search, string? Modality, int Limit)
    : IQuery<Result<IReadOnlyList<ClinicalLookupItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

public sealed class SearchDiagnosisDefinitionsQueryValidator : AbstractValidator<SearchDiagnosisDefinitionsQuery>
{
    public SearchDiagnosisDefinitionsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}

public sealed class SearchMedicationDefinitionsQueryValidator : AbstractValidator<SearchMedicationDefinitionsQuery>
{
    public SearchMedicationDefinitionsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}

public sealed class SearchProcedureDefinitionsQueryValidator : AbstractValidator<SearchProcedureDefinitionsQuery>
{
    public SearchProcedureDefinitionsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}

public sealed class SearchLabTestDefinitionsQueryValidator : AbstractValidator<SearchLabTestDefinitionsQuery>
{
    public SearchLabTestDefinitionsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}

public sealed class SearchRadiologyStudyDefinitionsQueryValidator : AbstractValidator<SearchRadiologyStudyDefinitionsQuery>
{
    public SearchRadiologyStudyDefinitionsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Modality).MaximumLength(20);
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}
