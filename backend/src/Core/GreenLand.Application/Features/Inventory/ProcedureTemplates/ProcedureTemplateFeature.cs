using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.ProcedureTemplates;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record ProcedureBomLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal StandardQuantity,
    Guid UomId,
    string UomCode,
    bool IsMandatory,
    SubstitutePolicy SubstitutePolicy,
    decimal? MinimumQuantity,
    decimal? MaximumQuantity,
    Guid? LogicalKitId,
    string? LogicalKitName,
    string? Note);

public sealed record ProcedureTemplateVersionDto(
    Guid Id,
    int VersionNumber,
    DateOnly EffectiveDate,
    ProcedureTemplateVersionStatus Status,
    DateTimeOffset? PublishedAt,
    string? ChangeSummary,
    IReadOnlyList<ProcedureBomLineDto> Lines);

public sealed record ProcedureTemplateDto(
    Guid Id,
    string ProcedureCode,
    string Name,
    string? ArabicName,
    Guid? DepartmentWarehouseId,
    string? DepartmentWarehouseName,
    Guid? FacilityId,
    bool IsActive,
    string? Notes,
    int? CurrentVersionNumber,
    IReadOnlyList<ProcedureTemplateVersionDto> Versions);

public sealed record ProcedureTemplateSummaryDto(
    Guid Id,
    string ProcedureCode,
    string Name,
    string? ArabicName,
    string? DepartmentWarehouseName,
    bool IsActive,
    int? CurrentVersionNumber,
    int VersionCount);

// ---- Template CRUD ------------------------------------------------------------------------------
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

public sealed record CreateProcedureTemplateCommand(
    string ProcedureCode,
    string Name,
    string? ArabicName = null,
    Guid? DepartmentWarehouseId = null,
    Guid? FacilityId = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:procedure-templates:write";

    public string EntityName => "ProcedureTemplate";

    public IEnumerable<Guid?> WarehouseIds => [DepartmentWarehouseId];
}

public sealed class CreateProcedureTemplateCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateProcedureTemplateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateProcedureTemplateCommand request, CancellationToken cancellationToken)
    {
        var code = request.ProcedureCode?.Trim() ?? string.Empty;

        var duplicate = await dbContext.ProcedureTemplates.AsNoTracking()
            .AnyAsync(t => t.ProcedureCode == code && t.DepartmentWarehouseId == request.DepartmentWarehouseId, cancellationToken);

        if (duplicate)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "ProcedureTemplate.Duplicate",
                "A template already exists for this procedure code and department."));
        }

        ProcedureTemplate template;

        try
        {
            template = ProcedureTemplate.Create(
                code, request.Name, request.ArabicName, request.DepartmentWarehouseId, request.FacilityId, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ProcedureTemplate.Invalid", ex.Message));
        }

        await unitOfWork.Repository<ProcedureTemplate>().AddAsync(template, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(template.Id);
    }
}

public sealed record AddProcedureTemplateVersionCommand(Guid TemplateId, DateOnly EffectiveDate, string? ChangeSummary = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:procedure-templates:write";

    public string EntityName => "ProcedureTemplateVersion";
}

public sealed class AddProcedureTemplateVersionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddProcedureTemplateVersionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddProcedureTemplateVersionCommand request, CancellationToken cancellationToken)
    {
        var template = await dbContext.ProcedureTemplates
            .Include(t => t.Versions)
            .FirstOrDefaultAsync(t => t.Id == request.TemplateId, cancellationToken);

        if (template is null)
            return Result.Failure<Guid>(Error.NotFound("ProcedureTemplate.NotFound", $"Template '{request.TemplateId}' was not found."));

        ProcedureTemplateVersion version;

        try
        {
            version = template.AddVersion(request.EffectiveDate, request.ChangeSummary);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("ProcedureTemplate.CannotAddVersion", ex.Message));
        }

        // The template is already tracked and the version carries an Id assigned in the entity, so
        // EF infers Modified and the insert becomes an UPDATE of a row never written (HIS-104).
        dbContext.ProcedureTemplateVersions.Add(version);

        unitOfWork.Repository<ProcedureTemplate>().Update(template);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(version.Id);
    }
}

public sealed record AddProcedureBomLineCommand(
    Guid TemplateId,
    int VersionNumber,
    Guid ItemId,
    decimal StandardQuantity,
    Guid UomId,
    bool IsMandatory = true,
    SubstitutePolicy SubstitutePolicy = SubstitutePolicy.None,
    decimal? MinimumQuantity = null,
    decimal? MaximumQuantity = null,
    Guid? LogicalKitId = null,
    string? Note = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:procedure-templates:write";

    public string EntityName => "ProcedureBomLine";
}

public sealed class AddProcedureBomLineCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddProcedureBomLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddProcedureBomLineCommand request, CancellationToken cancellationToken)
    {
        var template = await dbContext.ProcedureTemplates
            .Include(t => t.Versions).ThenInclude(v => v.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.TemplateId, cancellationToken);

        if (template is null)
            return Result.Failure<Guid>(Error.NotFound("ProcedureTemplate.NotFound", $"Template '{request.TemplateId}' was not found."));

        var version = template.Versions.FirstOrDefault(v => v.VersionNumber == request.VersionNumber);

        if (version is null)
            return Result.Failure<Guid>(Error.NotFound("ProcedureTemplate.VersionNotFound", "That version is not on this template."));

        if (!await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == request.ItemId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("ProcedureTemplate.InvalidItem", "The specified item does not exist."));

        if (request.LogicalKitId is { } kitId
            && !await dbContext.LogicalKits.AsNoTracking().AnyAsync(k => k.Id == kitId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("ProcedureTemplate.InvalidKit", "The specified kit does not exist."));
        }

        ProcedureBomLine line;

        try
        {
            line = version.AddLine(
                request.ItemId, request.StandardQuantity, request.UomId, request.IsMandatory,
                request.SubstitutePolicy, request.MinimumQuantity, request.MaximumQuantity,
                request.LogicalKitId, request.Note);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ProcedureTemplate.InvalidLine", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("ProcedureTemplate.InvalidLine", ex.Message));
        }

        // Same trap one level down: the version is tracked, the line is new (HIS-104).
        dbContext.ProcedureBomLines.Add(line);

        unitOfWork.Repository<ProcedureTemplate>().Update(template);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(line.Id);
    }
}

public sealed record RemoveProcedureBomLineCommand(Guid TemplateId, int VersionNumber, Guid LineId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:procedure-templates:write";

    public string EntityName => "ProcedureBomLine";

    public string? EntityId => LineId.ToString();
}

public sealed class RemoveProcedureBomLineCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RemoveProcedureBomLineCommand, Result>
{
    public async Task<Result> Handle(RemoveProcedureBomLineCommand request, CancellationToken cancellationToken)
    {
        var template = await dbContext.ProcedureTemplates
            .Include(t => t.Versions).ThenInclude(v => v.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.TemplateId, cancellationToken);

        if (template is null)
            return Result.Failure(Error.NotFound("ProcedureTemplate.NotFound", $"Template '{request.TemplateId}' was not found."));

        var version = template.Versions.FirstOrDefault(v => v.VersionNumber == request.VersionNumber);

        if (version is null)
            return Result.Failure(Error.NotFound("ProcedureTemplate.VersionNotFound", "That version is not on this template."));

        try
        {
            version.RemoveLine(request.LineId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("ProcedureTemplate.CannotRemoveLine", ex.Message));
        }

        unitOfWork.Repository<ProcedureTemplate>().Update(template);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record PublishProcedureTemplateVersionCommand(Guid TemplateId, int VersionNumber)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:procedure-templates:publish";

    public string EntityName => "ProcedureTemplateVersion";

    public string? EntityId => TemplateId.ToString();
}

/// <summary>
/// Freezes a draft as the protocol in force (spec §10.1). Separately permissioned from editing:
/// drafting a revised protocol and putting it into clinical use are different decisions.
/// </summary>
public sealed class PublishProcedureTemplateVersionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<PublishProcedureTemplateVersionCommand, Result>
{
    public async Task<Result> Handle(PublishProcedureTemplateVersionCommand request, CancellationToken cancellationToken)
    {
        var template = await dbContext.ProcedureTemplates
            .Include(t => t.Versions).ThenInclude(v => v.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.TemplateId, cancellationToken);

        if (template is null)
            return Result.Failure(Error.NotFound("ProcedureTemplate.NotFound", $"Template '{request.TemplateId}' was not found."));

        try
        {
            template.PublishVersion(request.VersionNumber);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("ProcedureTemplate.CannotPublish", ex.Message));
        }

        unitOfWork.Repository<ProcedureTemplate>().Update(template);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries -------------------------------------------------------------------------------------

public sealed record GetProcedureTemplateByIdQuery(Guid Id) : IQuery<Result<ProcedureTemplateDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:procedure-templates:read";
}

public sealed class GetProcedureTemplateByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetProcedureTemplateByIdQuery, Result<ProcedureTemplateDto>>
{
    public async Task<Result<ProcedureTemplateDto>> Handle(
        GetProcedureTemplateByIdQuery request, CancellationToken cancellationToken)
    {
        var template = await dbContext.ProcedureTemplates.AsNoTracking()
            .Where(t => t.Id == request.Id)
            .Select(t => new
            {
                t.Id,
                t.ProcedureCode,
                t.Name,
                t.ArabicName,
                t.DepartmentWarehouseId,
                t.FacilityId,
                t.IsActive,
                t.Notes,
                Versions = t.Versions.Select(v => new
                {
                    v.Id,
                    v.VersionNumber,
                    v.EffectiveDate,
                    v.Status,
                    v.PublishedAt,
                    v.ChangeSummary,
                    Lines = v.Lines.Select(l => new
                    {
                        l.Id,
                        l.ItemId,
                        l.StandardQuantity,
                        l.UomId,
                        l.IsMandatory,
                        l.SubstitutePolicy,
                        l.MinimumQuantity,
                        l.MaximumQuantity,
                        l.LogicalKitId,
                        l.Note,
                    }).ToList(),
                }).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (template is null)
            return Result.Failure<ProcedureTemplateDto>(Error.NotFound("ProcedureTemplate.NotFound", $"Template '{request.Id}' was not found."));

        var allLines = template.Versions.SelectMany(v => v.Lines).ToList();
        var itemIds = allLines.Select(l => l.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var uomIds = allLines.Select(l => l.UomId).Distinct().ToList();

        var uoms = await dbContext.UnitsOfMeasure.AsNoTracking()
            .Where(u => uomIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Code })
            .ToDictionaryAsync(u => u.Id, u => u.Code, cancellationToken);

        var kitIds = allLines.Where(l => l.LogicalKitId.HasValue).Select(l => l.LogicalKitId!.Value).Distinct().ToList();

        var kits = await dbContext.LogicalKits.AsNoTracking()
            .Where(k => kitIds.Contains(k.Id))
            .Select(k => new { k.Id, k.Name })
            .ToDictionaryAsync(k => k.Id, k => k.Name, cancellationToken);

        var warehouseName = template.DepartmentWarehouseId is { } warehouseId
            ? await dbContext.Warehouses.AsNoTracking().Where(w => w.Id == warehouseId).Select(w => w.Name).FirstOrDefaultAsync(cancellationToken)
            : null;

        var versionDtos = template.Versions
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new ProcedureTemplateVersionDto(
                v.Id, v.VersionNumber, v.EffectiveDate, v.Status, v.PublishedAt, v.ChangeSummary,
                v.Lines.Select(l => new ProcedureBomLineDto(
                    l.Id, l.ItemId, items[l.ItemId].Code, items[l.ItemId].Name, items[l.ItemId].ArabicName,
                    l.StandardQuantity, l.UomId, uoms.GetValueOrDefault(l.UomId, string.Empty),
                    l.IsMandatory, l.SubstitutePolicy, l.MinimumQuantity, l.MaximumQuantity,
                    l.LogicalKitId, l.LogicalKitId is { } k ? kits.GetValueOrDefault(k) : null, l.Note))
                    .ToList()))
            .ToList();

        var currentVersion = template.Versions
            .Where(v => v.Status == ProcedureTemplateVersionStatus.Published)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault();

        return Result.Success(new ProcedureTemplateDto(
            template.Id, template.ProcedureCode, template.Name, template.ArabicName,
            template.DepartmentWarehouseId, warehouseName, template.FacilityId,
            template.IsActive, template.Notes, currentVersion?.VersionNumber, versionDtos));
    }
}

public sealed record ListProcedureTemplatesQuery(string? Search = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<ProcedureTemplateSummaryDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:procedure-templates:read";
}

public sealed class ListProcedureTemplatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListProcedureTemplatesQuery, Result<IReadOnlyList<ProcedureTemplateSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<ProcedureTemplateSummaryDto>>> Handle(
        ListProcedureTemplatesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ProcedureTemplates.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(t => t.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(t => t.ProcedureCode.Contains(search) || t.Name.Contains(search));
        }

        var templates = await query
            .Select(t => new
            {
                t.Id,
                t.ProcedureCode,
                t.Name,
                t.ArabicName,
                t.DepartmentWarehouseId,
                t.IsActive,
                VersionCount = t.Versions.Count,
                CurrentVersionNumber = t.Versions
                    .Where(v => v.Status == ProcedureTemplateVersionStatus.Published)
                    .Select(v => (int?)v.VersionNumber)
                    .Max(),
            })
            .OrderBy(t => t.ProcedureCode)
            .ToListAsync(cancellationToken);

        var warehouseIds = templates.Where(t => t.DepartmentWarehouseId.HasValue)
            .Select(t => t.DepartmentWarehouseId!.Value).Distinct().ToList();

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name })
            .ToDictionaryAsync(w => w.Id, w => w.Name, cancellationToken);

        var dtos = templates
            .Select(t => new ProcedureTemplateSummaryDto(
                t.Id, t.ProcedureCode, t.Name, t.ArabicName,
                t.DepartmentWarehouseId is { } w ? warehouses.GetValueOrDefault(w) : null,
                t.IsActive, t.CurrentVersionNumber, t.VersionCount))
            .ToList();

        return Result.Success<IReadOnlyList<ProcedureTemplateSummaryDto>>(dtos);
    }
}
