using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.ClinicalReference.Admin;
using GreenLand.Application.Features.Emr.ClinicalReference.Queries.SearchClinicalLookup;
using GreenLand.Application.Features.Emr.GrowthCharts;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

/// <summary>
/// The clinical reference-data surface: fast autocomplete lookups for every clinical form
/// (policy §3/§39/§40) and the administration endpoints behind the Reference Data screens
/// (policy §5). Lookups return active values only; admin listings include inactive rows.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/reference")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ClinicalReferenceController(ISender sender) : ControllerBase
{
    // ---- Lookups (autocomplete) ----

    [HttpGet("lookup/{catalogCode}")]
    public async Task<IActionResult> LookupCatalog(
        string catalogCode, [FromQuery] string? search, [FromQuery] int limit,
        [FromQuery] string? parentCode, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SearchClinicalCatalogItemsQuery(catalogCode, search, NormalizeLimit(limit), parentCode),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("growth-chart/{patientId:guid}")]
    public async Task<IActionResult> GetGrowthChart(
        Guid patientId, [FromQuery] GrowthMeasure measure, CancellationToken cancellationToken)
        => (await sender.Send(new GetGrowthChartQuery(patientId, measure), cancellationToken)).ToActionResult(this);

    [HttpGet("growth-references/status")]
    public async Task<IActionResult> GetGrowthReferenceStatus(CancellationToken cancellationToken)
        => (await sender.Send(new GetGrowthReferenceStatusQuery(), cancellationToken)).ToActionResult(this);

    [HttpPost("growth-references/import")]
    public async Task<IActionResult> ImportGrowthReferences(
        ImportGrowthReferenceCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpGet("lookup-users")]
    public async Task<IActionResult> LookupUsers([FromQuery] string? search, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SearchUsersQuery(search, NormalizeLimit(limit)), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("lookup-diagnoses")]
    public async Task<IActionResult> LookupDiagnoses([FromQuery] string? search, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SearchDiagnosisDefinitionsQuery(search, NormalizeLimit(limit)), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("lookup-medications")]
    public async Task<IActionResult> LookupMedications([FromQuery] string? search, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SearchMedicationDefinitionsQuery(search, NormalizeLimit(limit)), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("lookup-procedures")]
    public async Task<IActionResult> LookupProcedures([FromQuery] string? search, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SearchProcedureDefinitionsQuery(search, NormalizeLimit(limit)), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("lookup-lab-tests")]
    public async Task<IActionResult> LookupLabTests([FromQuery] string? search, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SearchLabTestDefinitionsQuery(search, NormalizeLimit(limit)), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("lookup-radiology-studies")]
    public async Task<IActionResult> LookupRadiologyStudies([FromQuery] string? search, [FromQuery] string? modality, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SearchRadiologyStudyDefinitionsQuery(search, modality, NormalizeLimit(limit)), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Generic catalog administration ----

    [HttpGet("catalogs")]
    public async Task<IActionResult> ListCatalogs(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListClinicalCatalogsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("catalogs")]
    public async Task<IActionResult> CreateCatalog(CreateClinicalCatalogCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("catalogs/{catalogId:guid}/items")]
    public async Task<IActionResult> ListCatalogItems(Guid catalogId, [FromQuery] string? search, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListClinicalCatalogItemsQuery(
            catalogId, search, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 25 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("catalogs/{catalogId:guid}/items")]
    public async Task<IActionResult> CreateCatalogItem(Guid catalogId, [FromBody] CreateClinicalCatalogItemBody body, CancellationToken cancellationToken)
    {
        var command = new CreateClinicalCatalogItemCommand(
            catalogId, body.Code, body.NameEn, body.NameAr, body.DescriptionEn, body.DescriptionAr,
            body.ParentId, body.SynonymsCsv, body.StandardCode, body.CodingSystem, body.DisplayOrder);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("catalog-items/{itemId:guid}")]
    public async Task<IActionResult> UpdateCatalogItem(Guid itemId, [FromBody] UpdateClinicalCatalogItemBody body, CancellationToken cancellationToken)
    {
        var command = new UpdateClinicalCatalogItemCommand(
            itemId, body.NameEn, body.NameAr, body.DescriptionEn, body.DescriptionAr, body.ParentId,
            body.SynonymsCsv, body.StandardCode, body.CodingSystem, body.DisplayOrder,
            body.EffectiveFrom, body.EffectiveTo);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("catalog-items/{itemId:guid}/active")]
    public async Task<IActionResult> SetCatalogItemActive(Guid itemId, [FromBody] SetActiveBody body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetClinicalCatalogItemActiveCommand(itemId, body.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Definition administration ----

    [HttpGet("diagnoses")]
    public async Task<IActionResult> ListDiagnoses([FromQuery] string? search, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListDiagnosisDefinitionsQuery(
            search, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 25 : pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("diagnoses")]
    public async Task<IActionResult> CreateDiagnosis(CreateDiagnosisDefinitionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("diagnoses/{id:guid}")]
    public async Task<IActionResult> UpdateDiagnosis(Guid id, [FromBody] UpdateDiagnosisDefinitionCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("medications")]
    public async Task<IActionResult> ListMedications([FromQuery] string? search, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListMedicationDefinitionsQuery(
            search, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 25 : pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("medications")]
    public async Task<IActionResult> CreateMedication(CreateMedicationDefinitionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("medications/{id:guid}")]
    public async Task<IActionResult> UpdateMedication(Guid id, [FromBody] UpdateMedicationDefinitionCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("procedures")]
    public async Task<IActionResult> ListProcedures([FromQuery] string? search, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListProcedureDefinitionsQuery(
            search, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 25 : pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("procedures")]
    public async Task<IActionResult> CreateProcedure(CreateProcedureDefinitionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("procedures/{id:guid}")]
    public async Task<IActionResult> UpdateProcedure(Guid id, [FromBody] UpdateProcedureDefinitionCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("lab-tests")]
    public async Task<IActionResult> ListLabTests([FromQuery] string? search, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListLabTestDefinitionsQuery(
            search, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 25 : pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("lab-tests")]
    public async Task<IActionResult> CreateLabTest(CreateLabTestDefinitionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("lab-tests/{id:guid}")]
    public async Task<IActionResult> UpdateLabTest(Guid id, [FromBody] UpdateLabTestDefinitionCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("radiology-studies")]
    public async Task<IActionResult> ListRadiologyStudies([FromQuery] string? search, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListRadiologyStudyDefinitionsQuery(
            search, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 25 : pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("radiology-studies")]
    public async Task<IActionResult> CreateRadiologyStudy(CreateRadiologyStudyDefinitionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("radiology-studies/{id:guid}")]
    public async Task<IActionResult> UpdateRadiologyStudy(Guid id, [FromBody] UpdateRadiologyStudyDefinitionCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("definitions/{kind}/{id:guid}/active")]
    public async Task<IActionResult> SetDefinitionActive(ClinicalDefinitionKind kind, Guid id, [FromBody] SetActiveBody body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetClinicalDefinitionActiveCommand(kind, id, body.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    private static int NormalizeLimit(int limit) => limit is < 1 or > 50 ? 20 : limit;
}

public sealed record SetActiveBody(bool IsActive);

public sealed record CreateClinicalCatalogItemBody(
    string Code, string NameEn, string? NameAr, string? DescriptionEn, string? DescriptionAr,
    Guid? ParentId, string? SynonymsCsv, string? StandardCode, string? CodingSystem, int DisplayOrder);

public sealed record UpdateClinicalCatalogItemBody(
    string NameEn, string? NameAr, string? DescriptionEn, string? DescriptionAr,
    Guid? ParentId, string? SynonymsCsv, string? StandardCode, string? CodingSystem,
    int DisplayOrder, DateOnly? EffectiveFrom, DateOnly? EffectiveTo);
