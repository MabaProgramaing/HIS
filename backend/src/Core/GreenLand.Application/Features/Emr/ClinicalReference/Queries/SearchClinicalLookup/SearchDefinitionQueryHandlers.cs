using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalReference.Queries.SearchClinicalLookup;

public sealed class SearchDiagnosisDefinitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SearchDiagnosisDefinitionsQuery, Result<IReadOnlyList<ClinicalLookupItemDto>>>
{
    public async Task<Result<IReadOnlyList<ClinicalLookupItemDto>>> Handle(
        SearchDiagnosisDefinitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.DiagnosisDefinitions.AsNoTracking().Where(d => d.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(d =>
                d.NameEn.ToLower().Contains(term)
                || (d.NameAr != null && d.NameAr.ToLower().Contains(term))
                || d.Code.ToLower().Contains(term)
                || (d.SynonymsCsv != null && d.SynonymsCsv.ToLower().Contains(term))
                || (d.StandardCode != null && d.StandardCode.ToLower().Contains(term)));
        }

        var items = await query
            .OrderBy(d => d.DisplayOrder).ThenBy(d => d.NameEn)
            .Take(request.Limit)
            .Select(d => new ClinicalLookupItemDto(d.Id, d.Code, d.NameEn, d.NameAr, d.StandardCode ?? d.Chapter))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ClinicalLookupItemDto>>(items);
    }
}

public sealed class SearchMedicationDefinitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SearchMedicationDefinitionsQuery, Result<IReadOnlyList<ClinicalLookupItemDto>>>
{
    public async Task<Result<IReadOnlyList<ClinicalLookupItemDto>>> Handle(
        SearchMedicationDefinitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.MedicationDefinitions.AsNoTracking().Where(m => m.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(m =>
                m.NameEn.ToLower().Contains(term)
                || (m.NameAr != null && m.NameAr.ToLower().Contains(term))
                || (m.GenericName != null && m.GenericName.ToLower().Contains(term))
                || (m.BrandName != null && m.BrandName.ToLower().Contains(term))
                || m.Code.ToLower().Contains(term)
                || (m.SynonymsCsv != null && m.SynonymsCsv.ToLower().Contains(term)));
        }

        var items = await query
            .OrderBy(m => m.DisplayOrder).ThenBy(m => m.NameEn)
            .Take(request.Limit)
            .Select(m => new ClinicalLookupItemDto(
                m.Id, m.Code, m.NameEn, m.NameAr,
                m.Strength == null ? m.Form : m.Form == null ? m.Strength : m.Strength + " · " + m.Form))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ClinicalLookupItemDto>>(items);
    }
}

public sealed class SearchProcedureDefinitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SearchProcedureDefinitionsQuery, Result<IReadOnlyList<ClinicalLookupItemDto>>>
{
    public async Task<Result<IReadOnlyList<ClinicalLookupItemDto>>> Handle(
        SearchProcedureDefinitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ProcedureDefinitions.AsNoTracking().Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.NameEn.ToLower().Contains(term)
                || (p.NameAr != null && p.NameAr.ToLower().Contains(term))
                || p.Code.ToLower().Contains(term)
                || (p.SynonymsCsv != null && p.SynonymsCsv.ToLower().Contains(term))
                || (p.StandardCode != null && p.StandardCode.ToLower().Contains(term)));
        }

        var items = await query
            .OrderBy(p => p.DisplayOrder).ThenBy(p => p.NameEn)
            .Take(request.Limit)
            .Select(p => new ClinicalLookupItemDto(p.Id, p.Code, p.NameEn, p.NameAr, p.Category))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ClinicalLookupItemDto>>(items);
    }
}

public sealed class SearchLabTestDefinitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SearchLabTestDefinitionsQuery, Result<IReadOnlyList<ClinicalLookupItemDto>>>
{
    public async Task<Result<IReadOnlyList<ClinicalLookupItemDto>>> Handle(
        SearchLabTestDefinitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LabTestDefinitions.AsNoTracking().Where(l => l.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(l =>
                l.NameEn.ToLower().Contains(term)
                || (l.NameAr != null && l.NameAr.ToLower().Contains(term))
                || l.Code.ToLower().Contains(term)
                || (l.SynonymsCsv != null && l.SynonymsCsv.ToLower().Contains(term))
                || (l.StandardCode != null && l.StandardCode.ToLower().Contains(term)));
        }

        var items = await query
            .OrderBy(l => l.DisplayOrder).ThenBy(l => l.NameEn)
            .Take(request.Limit)
            .Select(l => new ClinicalLookupItemDto(l.Id, l.Code, l.NameEn, l.NameAr, l.SpecimenType ?? l.Category))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ClinicalLookupItemDto>>(items);
    }
}

public sealed class SearchRadiologyStudyDefinitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SearchRadiologyStudyDefinitionsQuery, Result<IReadOnlyList<ClinicalLookupItemDto>>>
{
    public async Task<Result<IReadOnlyList<ClinicalLookupItemDto>>> Handle(
        SearchRadiologyStudyDefinitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.RadiologyStudyDefinitions.AsNoTracking().Where(r => r.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Modality))
        {
            var modality = request.Modality.Trim().ToUpperInvariant();
            query = query.Where(r => r.Modality == modality);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(r =>
                r.NameEn.ToLower().Contains(term)
                || (r.NameAr != null && r.NameAr.ToLower().Contains(term))
                || r.Code.ToLower().Contains(term)
                || (r.SynonymsCsv != null && r.SynonymsCsv.ToLower().Contains(term))
                || (r.BodyRegion != null && r.BodyRegion.ToLower().Contains(term)));
        }

        var items = await query
            .OrderBy(r => r.DisplayOrder).ThenBy(r => r.NameEn)
            .Take(request.Limit)
            .Select(r => new ClinicalLookupItemDto(
                r.Id, r.Code, r.NameEn, r.NameAr,
                r.BodyRegion == null ? r.Modality : r.Modality + " · " + r.BodyRegion))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ClinicalLookupItemDto>>(items);
    }
}
