using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalReference.Admin;

public sealed class ListDiagnosisDefinitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDiagnosisDefinitionsQuery, Result<PagedResult<DiagnosisDefinitionDto>>>
{
    public async Task<Result<PagedResult<DiagnosisDefinitionDto>>> Handle(
        ListDiagnosisDefinitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.DiagnosisDefinitions.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(d =>
                d.NameEn.ToLower().Contains(term)
                || (d.NameAr != null && d.NameAr.ToLower().Contains(term))
                || d.Code.ToLower().Contains(term)
                || (d.StandardCode != null && d.StandardCode.ToLower().Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(d => d.DisplayOrder).ThenBy(d => d.NameEn).ThenBy(d => d.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(d => new DiagnosisDefinitionDto(
                d.Id, d.Code, d.NameEn, d.NameAr, d.Chapter, d.SynonymsCsv,
                d.StandardCode, d.CodingSystem, d.CodingSystemVersion, d.IsActive, d.DisplayOrder))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<DiagnosisDefinitionDto>(
            items, totalCount, request.PageNumber, request.PageSize));
    }
}

public sealed class ListMedicationDefinitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListMedicationDefinitionsQuery, Result<PagedResult<MedicationDefinitionDto>>>
{
    public async Task<Result<PagedResult<MedicationDefinitionDto>>> Handle(
        ListMedicationDefinitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.MedicationDefinitions.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(m =>
                m.NameEn.ToLower().Contains(term)
                || (m.NameAr != null && m.NameAr.ToLower().Contains(term))
                || (m.GenericName != null && m.GenericName.ToLower().Contains(term))
                || m.Code.ToLower().Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(m => m.DisplayOrder).ThenBy(m => m.NameEn).ThenBy(m => m.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(m => new MedicationDefinitionDto(
                m.Id, m.Code, m.NameEn, m.NameAr, m.GenericName, m.BrandName, m.Form, m.Strength,
                m.DefaultRouteCode, m.DefaultDoseUnitCode, m.IsHighAlert, m.IsControlled,
                m.SynonymsCsv, m.StandardCode, m.CodingSystem, m.IsActive, m.DisplayOrder))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<MedicationDefinitionDto>(
            items, totalCount, request.PageNumber, request.PageSize));
    }
}

public sealed class ListProcedureDefinitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListProcedureDefinitionsQuery, Result<PagedResult<ProcedureDefinitionDto>>>
{
    public async Task<Result<PagedResult<ProcedureDefinitionDto>>> Handle(
        ListProcedureDefinitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ProcedureDefinitions.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.NameEn.ToLower().Contains(term)
                || (p.NameAr != null && p.NameAr.ToLower().Contains(term))
                || p.Code.ToLower().Contains(term)
                || (p.Category != null && p.Category.ToLower().Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(p => p.DisplayOrder).ThenBy(p => p.NameEn).ThenBy(p => p.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(p => new ProcedureDefinitionDto(
                p.Id, p.Code, p.NameEn, p.NameAr, p.Category, p.Specialty, p.DefaultDurationMinutes,
                p.IsSurgical, p.RequiresAnesthesia, p.RequiresOperatingRoom, p.RequiresConsent,
                p.SynonymsCsv, p.StandardCode, p.CodingSystem, p.IsActive, p.DisplayOrder))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<ProcedureDefinitionDto>(
            items, totalCount, request.PageNumber, request.PageSize));
    }
}

public sealed class ListLabTestDefinitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLabTestDefinitionsQuery, Result<PagedResult<LabTestDefinitionDto>>>
{
    public async Task<Result<PagedResult<LabTestDefinitionDto>>> Handle(
        ListLabTestDefinitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LabTestDefinitions.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(l =>
                l.NameEn.ToLower().Contains(term)
                || (l.NameAr != null && l.NameAr.ToLower().Contains(term))
                || l.Code.ToLower().Contains(term)
                || (l.Category != null && l.Category.ToLower().Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(l => l.DisplayOrder).ThenBy(l => l.NameEn).ThenBy(l => l.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(l => new LabTestDefinitionDto(
                l.Id, l.Code, l.NameEn, l.NameAr, l.Category, l.SpecimenType, l.DefaultUnitCode,
                l.ReferenceRangeLow, l.ReferenceRangeHigh, l.SynonymsCsv, l.StandardCode,
                l.CodingSystem, l.IsActive, l.DisplayOrder))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<LabTestDefinitionDto>(
            items, totalCount, request.PageNumber, request.PageSize));
    }
}

public sealed class ListRadiologyStudyDefinitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRadiologyStudyDefinitionsQuery, Result<PagedResult<RadiologyStudyDefinitionDto>>>
{
    public async Task<Result<PagedResult<RadiologyStudyDefinitionDto>>> Handle(
        ListRadiologyStudyDefinitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.RadiologyStudyDefinitions.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(r =>
                r.NameEn.ToLower().Contains(term)
                || (r.NameAr != null && r.NameAr.ToLower().Contains(term))
                || r.Code.ToLower().Contains(term)
                || r.Modality.ToLower().Contains(term)
                || (r.BodyRegion != null && r.BodyRegion.ToLower().Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(r => r.DisplayOrder).ThenBy(r => r.NameEn).ThenBy(r => r.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(r => new RadiologyStudyDefinitionDto(
                r.Id, r.Code, r.NameEn, r.NameAr, r.Modality, r.BodyRegion, r.RequiresContrast,
                r.SynonymsCsv, r.StandardCode, r.CodingSystem, r.IsActive, r.DisplayOrder))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<RadiologyStudyDefinitionDto>(
            items, totalCount, request.PageNumber, request.PageSize));
    }
}
