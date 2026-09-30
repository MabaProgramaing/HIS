using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Alerting;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Alerting;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>One statement of who is told when an inventory event happens, as the settings page shows it.</summary>
public sealed record InventoryAlertRuleDto(
    Guid Id,
    string EventType,
    string EventTitle,
    string Module,
    Guid? FacilityId,
    string? FacilityName,
    string? FacilityArabicName,
    Guid RecipientRoleId,
    string RecipientRoleName,
    bool IsActive,
    DateTimeOffset CreatedAt);

public sealed record AlertEventTypeDto(string EventType, string Title, string Module);

public sealed record AlertRoleOptionDto(Guid Id, string Name);

public sealed record AlertFacilityOptionDto(Guid Id, string Code, string Name, string? ArabicName);

/// <summary>
/// Everything the create dialog needs to offer: the alertable events, the roles a rule can name and
/// the facilities it can be narrowed to. Roles come here rather than from the admin roles endpoint
/// because an inventory administrator is not an identity administrator.
/// </summary>
public sealed record AlertRuleCatalogDto(
    IReadOnlyList<AlertEventTypeDto> EventTypes,
    IReadOnlyList<AlertRoleOptionDto> Roles,
    IReadOnlyList<AlertFacilityOptionDto> Facilities);

// ---- Create ----------------------------------------------------------------------------------
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

public sealed record CreateAlertRuleCommand(string EventType, Guid RecipientRoleId, Guid? FacilityId = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:alert-rules:manage";

    public string EntityName => "InventoryAlertRule";
}

public sealed class CreateAlertRuleCommandValidator : AbstractValidator<CreateAlertRuleCommand>
{
    public CreateAlertRuleCommandValidator()
    {
        RuleFor(x => x.EventType).NotEmpty().MaximumLength(200)
            .Must(AlertCatalog.IsAlertable)
            .WithMessage("Only an alertable inventory event can have a rule; see the catalog.");
        RuleFor(x => x.RecipientRoleId).NotEmpty();
        RuleFor(x => x.FacilityId).NotEqual(Guid.Empty).When(x => x.FacilityId.HasValue);
    }
}

/// <summary>
/// One rule per (event, facility, role): the same role told twice about the same thing is noise, and
/// the second row would be the one nobody remembers switching off. A group-wide rule (no facility)
/// and a facility rule for the same event may coexist -- the facility one is the override.
/// </summary>
public sealed class CreateAlertRuleCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateAlertRuleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateAlertRuleCommand request, CancellationToken cancellationToken)
    {
        var eventType = request.EventType.Trim();

        if (!await dbContext.Roles.AnyAsync(r => r.Id == request.RecipientRoleId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("AlertRule.UnknownRole", "The recipient role does not exist."));

        if (request.FacilityId is { } facilityId && !await dbContext.Facilities.AnyAsync(f => f.Id == facilityId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("AlertRule.UnknownFacility", "The facility does not exist."));

        var duplicate = await dbContext.InventoryAlertRules.AnyAsync(
            r => r.EventType == eventType && r.RecipientRoleId == request.RecipientRoleId && r.FacilityId == request.FacilityId,
            cancellationToken);

        if (duplicate)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "AlertRule.Duplicate", "This role is already notified about this event for this facility."));
        }

        var rule = InventoryAlertRule.Create(eventType, request.RecipientRoleId, request.FacilityId);

        await unitOfWork.Repository<InventoryAlertRule>().AddAsync(rule, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(rule.Id);
    }
}

// ---- Switch on / off -------------------------------------------------------------------------

public sealed record SetAlertRuleActiveCommand(Guid Id, bool IsActive)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:alert-rules:manage";

    public string EntityName => "InventoryAlertRule";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.InventoryAlertRule;
}

public sealed class SetAlertRuleActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetAlertRuleActiveCommand, Result>
{
    public async Task<Result> Handle(SetAlertRuleActiveCommand request, CancellationToken cancellationToken)
    {
        var rule = await unitOfWork.Repository<InventoryAlertRule>().GetByIdAsync(request.Id, cancellationToken);

        if (rule is null)
            return Result.Failure(Error.NotFound("AlertRule.NotFound", $"Alert rule '{request.Id}' was not found."));

        rule.SetActive(request.IsActive);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Delete ----------------------------------------------------------------------------------

public sealed record DeleteAlertRuleCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:alert-rules:manage";

    public string EntityName => "InventoryAlertRule";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.InventoryAlertRule;
}

/// <summary>Soft: the save interceptor turns the removal into <c>IsDeleted</c>, so the audit trail keeps the row.</summary>
public sealed class DeleteAlertRuleCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteAlertRuleCommand, Result>
{
    public async Task<Result> Handle(DeleteAlertRuleCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<InventoryAlertRule>();

        if (await repository.GetByIdAsync(request.Id, cancellationToken) is null)
            return Result.Failure(Error.NotFound("AlertRule.NotFound", $"Alert rule '{request.Id}' was not found."));

        await repository.SoftDeleteAsync(request.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- List ------------------------------------------------------------------------------------

public sealed record ListAlertRulesQuery(string? EventType = null, bool IncludeInactive = true)
    : IQuery<Result<IReadOnlyList<InventoryAlertRuleDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:alert-rules:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

/// <summary>
/// Scoped the way the rules themselves resolve: a facility-bound reader sees their own facility's
/// rules and the group-wide ones, because both decide who is told at their site.
/// </summary>
public sealed class ListAlertRulesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAlertRulesQuery, Result<IReadOnlyList<InventoryAlertRuleDto>>>
{
    public async Task<Result<IReadOnlyList<InventoryAlertRuleDto>>> Handle(ListAlertRulesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.InventoryAlertRules.AsNoTracking();

        if (request.FacilityId is { } facilityId)
            query = query.Where(r => r.FacilityId == null || r.FacilityId == facilityId);

        if (!string.IsNullOrWhiteSpace(request.EventType))
        {
            var eventType = request.EventType.Trim();
            query = query.Where(r => r.EventType == eventType);
        }

        if (!request.IncludeInactive)
            query = query.Where(r => r.IsActive);

        var rows = await query
            .Select(r => new
            {
                r.Id,
                r.EventType,
                r.FacilityId,
                FacilityName = dbContext.Facilities.Where(f => f.Id == r.FacilityId).Select(f => f.Name).FirstOrDefault(),
                FacilityArabicName = dbContext.Facilities.Where(f => f.Id == r.FacilityId).Select(f => f.ArabicName).FirstOrDefault(),
                r.RecipientRoleId,
                RoleName = dbContext.Roles.Where(x => x.Id == r.RecipientRoleId).Select(x => x.Name).FirstOrDefault(),
                r.IsActive,
                r.CreatedAt,
            })
            .OrderBy(r => r.EventType)
            .ThenBy(r => r.FacilityId == null ? 0 : 1)
            .ThenBy(r => r.RecipientRoleId)
            .ToListAsync(cancellationToken);

        var result = rows
            .Select(r => new InventoryAlertRuleDto(
                r.Id, r.EventType, AlertCatalog.TitleFor(r.EventType), AlertCatalog.ModuleFor(r.EventType)?.ToString() ?? "Inventory",
                r.FacilityId, r.FacilityName, r.FacilityArabicName,
                r.RecipientRoleId, r.RoleName ?? "-", r.IsActive, r.CreatedAt))
            .ToList();

        return Result.Success<IReadOnlyList<InventoryAlertRuleDto>>(result);
    }
}

// ---- Catalog ---------------------------------------------------------------------------------

public sealed record GetAlertRuleCatalogQuery : IQuery<Result<AlertRuleCatalogDto>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:alert-rules:read";
}

public sealed class GetAlertRuleCatalogQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetAlertRuleCatalogQuery, Result<AlertRuleCatalogDto>>
{
    public async Task<Result<AlertRuleCatalogDto>> Handle(GetAlertRuleCatalogQuery request, CancellationToken cancellationToken)
    {
        var roles = await dbContext.Roles.AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new AlertRoleOptionDto(r.Id, r.Name))
            .ToListAsync(cancellationToken);

        var facilities = await dbContext.Facilities.AsNoTracking()
            .Where(f => f.IsActive)
            .OrderBy(f => f.Name)
            .Select(f => new AlertFacilityOptionDto(f.Id, f.Code, f.Name, f.ArabicName))
            .ToListAsync(cancellationToken);

        return Result.Success(new AlertRuleCatalogDto(AlertCatalog.EventTypes, roles, facilities));
    }
}
