using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.ControlledDrugs;

// ---- Who may touch a controlled drug, where (spec §22; HIS-090) ---------------------------------
//
// `pharmacy:controlled:*` answers "may this person use the controlled-drug screens at all". It
// cannot answer "is this person authorized for schedule II at the theatre satellite this month",
// which is the question a regulator asks and the one a diversion investigation starts from. That
// needs a matrix of role × location × schedule × dates, and answering it with permissions would
// mean a permission per location per schedule.

public sealed record ControlledAuthorizationDto(
    Guid Id,
    Guid? PharmacyLocationId,
    string? PharmacyLocationName,
    Guid RoleId,
    string RoleName,
    Guid? ControlledCategoryItemId,
    string? ControlledCategoryName,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    string? Notes);

/// <summary>
/// The custody gate (spec §22). Static, like the other pharmacy gates, so the dispensing and
/// register handlers can call it without another constructor argument.
/// </summary>
public static class ControlledAuthorizationGate
{
    /// <summary>
    /// Whether this user's roles authorize them for this location and schedule today.
    ///
    /// An empty matrix authorizes everyone. That is deliberate: this ships into hospitals that are
    /// already running, and a feature that locks the controlled cupboard the moment it deploys is a
    /// feature that gets reverted at two in the morning. The matrix binds once somebody fills it in
    /// — and <see cref="IsConfiguredAsync"/> is what the screens use to say whether it is in force.
    /// </summary>
    public static async Task<bool> IsAuthorizedAsync(
        IApplicationDbContext dbContext,
        Guid userId,
        Guid pharmacyLocationId,
        Guid? controlledCategoryItemId,
        DateOnly onDate,
        CancellationToken cancellationToken)
    {
        var rows = await dbContext.ControlledAuthorizations.AsNoTracking()
            .Where(a => a.IsActive)
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return true;

        var roleIds = await RoleIdsOfAsync(dbContext, userId, cancellationToken);

        if (roleIds.Count == 0)
            return false;

        return rows.Any(a => roleIds.Contains(a.RoleId) && a.Covers(pharmacyLocationId, controlledCategoryItemId, onDate));
    }

    /// <summary>Whether anybody has filled the matrix in. Until they have, it authorizes everyone.</summary>
    public static Task<bool> IsConfiguredAsync(IApplicationDbContext dbContext, CancellationToken cancellationToken) =>
        dbContext.ControlledAuthorizations.AsNoTracking().AnyAsync(a => a.IsActive, cancellationToken);

    /// <summary>The schedule of a medicine, which is what an authorization is granted against.</summary>
    public static Task<Guid?> ScheduleOfAsync(
        IApplicationDbContext dbContext, Guid medicationConceptId, CancellationToken cancellationToken) =>
        dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => c.Id == medicationConceptId)
            .Select(c => c.ControlledCategoryItemId)
            .FirstOrDefaultAsync(cancellationToken);

    private static async Task<List<Guid>> RoleIdsOfAsync(
        IApplicationDbContext dbContext, Guid userId, CancellationToken cancellationToken) =>
        await dbContext.AppUsers.AsNoTracking()
            .Where(u => u.Id == userId)
            .SelectMany(u => u.Roles)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);
}

// ---- Queries and commands ----------------------------------------------------------------------

public sealed record ControlledAuthorizationsQuery(Guid? PharmacyLocationId = null, bool ActiveOnly = true)
    : IQuery<Result<IReadOnlyList<ControlledAuthorizationDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:controlled:read";
}

public sealed class ControlledAuthorizationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ControlledAuthorizationsQuery, Result<IReadOnlyList<ControlledAuthorizationDto>>>
{
    public async Task<Result<IReadOnlyList<ControlledAuthorizationDto>>> Handle(
        ControlledAuthorizationsQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.ControlledAuthorizations.AsNoTracking()
            .Where(a => !request.ActiveOnly || a.IsActive)
            .Where(a => request.PharmacyLocationId == null
                        || a.PharmacyLocationId == null
                        || a.PharmacyLocationId == request.PharmacyLocationId)
            .Select(a => new ControlledAuthorizationDto(
                a.Id,
                a.PharmacyLocationId,
                dbContext.PharmacyLocations.Where(l => l.Id == a.PharmacyLocationId).Select(l => l.NameEn).FirstOrDefault(),
                a.RoleId,
                dbContext.Roles.Where(r => r.Id == a.RoleId).Select(r => r.Name).FirstOrDefault() ?? string.Empty,
                a.ControlledCategoryItemId,
                dbContext.ClinicalCatalogItems.Where(i => i.Id == a.ControlledCategoryItemId).Select(i => i.NameEn).FirstOrDefault(),
                a.EffectiveFrom,
                a.EffectiveTo,
                a.IsActive,
                a.Notes))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ControlledAuthorizationDto>>(
            rows.OrderBy(a => a.RoleName).ThenBy(a => a.PharmacyLocationName).ToList());
    }
}

/// <summary>Grants a role custody of a schedule at a location, between two dates (spec §22).</summary>
public sealed record GrantControlledAuthorizationCommand(
    Guid RoleId,
    DateOnly EffectiveFrom,
    Guid? PharmacyLocationId = null,
    Guid? ControlledCategoryItemId = null,
    DateOnly? EffectiveTo = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:controlled:authorize";

    public string EntityName => "ControlledAuthorization";

    public string? EntityId => RoleId.ToString();

    public string? Summary =>
        $"Controlled custody granted to role {RoleId}"
        + (PharmacyLocationId is null ? " at every location" : $" at location {PharmacyLocationId}")
        + (ControlledCategoryItemId is null ? ", every schedule" : $", schedule {ControlledCategoryItemId}")
        + $", from {EffectiveFrom:yyyy-MM-dd}"
        + (EffectiveTo is null ? " (open-ended)" : $" to {EffectiveTo:yyyy-MM-dd}");
}

public sealed class GrantControlledAuthorizationCommandValidator : AbstractValidator<GrantControlledAuthorizationCommand>
{
    public GrantControlledAuthorizationCommandValidator()
    {
        RuleFor(x => x.RoleId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.EffectiveTo)
            .GreaterThanOrEqualTo(x => x.EffectiveFrom)
            .When(x => x.EffectiveTo is not null)
            .WithMessage("An authorization cannot end before it starts.");
    }
}

public sealed class GrantControlledAuthorizationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<GrantControlledAuthorizationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(GrantControlledAuthorizationCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Roles.AsNoTracking().AnyAsync(r => r.Id == request.RoleId, cancellationToken))
            return Result.Failure<Guid>(Error.NotFound("Role.NotFound", "The role does not exist."));

        if (request.PharmacyLocationId is { } locationId
            && !await dbContext.PharmacyLocations.AsNoTracking().AnyAsync(l => l.Id == locationId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.NotFound("PharmacyLocation.NotFound", "The pharmacy location does not exist."));
        }

        var existing = await dbContext.ControlledAuthorizations
            .FirstOrDefaultAsync(
                a => a.RoleId == request.RoleId
                     && a.PharmacyLocationId == request.PharmacyLocationId
                     && a.ControlledCategoryItemId == request.ControlledCategoryItemId
                     && a.IsActive,
                cancellationToken);

        try
        {
            if (existing is null)
            {
                var created = ControlledAuthorization.Create(
                    request.RoleId, request.EffectiveFrom, request.PharmacyLocationId,
                    request.ControlledCategoryItemId, request.EffectiveTo, request.Notes);

                await unitOfWork.Repository<ControlledAuthorization>().AddAsync(created, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success(created.Id);
            }

            existing.Revise(request.EffectiveFrom, request.EffectiveTo, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ControlledAuthorization.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(existing.Id);
    }
}

/// <summary>
/// Withdraws an authorization. Never a delete: who was authorized last March is a question somebody
/// will ask, and a row that is gone cannot answer it.
/// </summary>
public sealed record WithdrawControlledAuthorizationCommand(Guid Id)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:controlled:authorize";

    public string EntityName => "ControlledAuthorization";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Controlled authorization {Id} withdrawn";
}

public sealed class WithdrawControlledAuthorizationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<WithdrawControlledAuthorizationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(WithdrawControlledAuthorizationCommand request, CancellationToken cancellationToken)
    {
        var row = await dbContext.ControlledAuthorizations.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (row is null)
            return Result.Failure<Guid>(Error.NotFound("ControlledAuthorization.NotFound", "The authorization does not exist."));

        row.Withdraw();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(row.Id);
    }
}
