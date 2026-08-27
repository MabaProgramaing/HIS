using FluentValidation;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference.DTOs;

namespace GreenLand.Application.Features.Emr.ClinicalReference.Admin;

// Paged admin listings for the five definition masters — searchable, inactive included (policy §5/§39).

public sealed record ListDiagnosisDefinitionsQuery(string? Search, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<DiagnosisDefinitionDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

public sealed record ListMedicationDefinitionsQuery(string? Search, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<MedicationDefinitionDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

public sealed record ListProcedureDefinitionsQuery(string? Search, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<ProcedureDefinitionDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

public sealed record ListLabTestDefinitionsQuery(string? Search, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<LabTestDefinitionDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

public sealed record ListRadiologyStudyDefinitionsQuery(string? Search, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<RadiologyStudyDefinitionDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

public sealed class ListDiagnosisDefinitionsQueryValidator : AbstractValidator<ListDiagnosisDefinitionsQuery>
{
    public ListDiagnosisDefinitionsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

public sealed class ListMedicationDefinitionsQueryValidator : AbstractValidator<ListMedicationDefinitionsQuery>
{
    public ListMedicationDefinitionsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

public sealed class ListProcedureDefinitionsQueryValidator : AbstractValidator<ListProcedureDefinitionsQuery>
{
    public ListProcedureDefinitionsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

public sealed class ListLabTestDefinitionsQueryValidator : AbstractValidator<ListLabTestDefinitionsQuery>
{
    public ListLabTestDefinitionsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

public sealed class ListRadiologyStudyDefinitionsQueryValidator : AbstractValidator<ListRadiologyStudyDefinitionsQuery>
{
    public ListRadiologyStudyDefinitionsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
