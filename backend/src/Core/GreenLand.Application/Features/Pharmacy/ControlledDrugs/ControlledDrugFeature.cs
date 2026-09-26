using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.ControlledDrugs;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record RegisterEntryDto(
    Guid Id,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    Guid MedicationConceptId,
    string MedicationName,
    Guid MedicationProductId,
    string ProductBrandName,
    Guid? StockLotId,
    string? LotNumber,
    ControlledRegisterEntryType EntryType,
    decimal Quantity,
    decimal SignedQuantity,
    decimal RunningBalance,
    DateTimeOffset OccurredAt,
    Guid PerformedByUserId,
    string PerformedByName,
    Guid? WitnessUserId,
    string? WitnessName,
    Guid? PatientId,
    string? PatientName,
    Guid? InventoryTransactionId,
    string? ReasonName,
    string? Notes);

/// <summary>
/// The register for one product at one location over a period, with the running balance the paper
/// register would carry (spec §22, §46.4).
/// </summary>
public sealed record ControlledRegisterDto(
    Guid PharmacyLocationId,
    Guid MedicationProductId,
    Guid? StockLotId,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    decimal OpeningBalance,
    decimal ClosingBalance,
    IReadOnlyList<RegisterEntryDto> Entries);

public sealed record ReconciliationDto(
    Guid Id,
    string Number,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    Guid MedicationConceptId,
    string MedicationName,
    Guid MedicationProductId,
    string ProductBrandName,
    Guid? StockLotId,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    decimal OpeningBalance,
    decimal ExpectedClosingBalance,
    decimal CountedClosingBalance,
    decimal Variance,
    ControlledReconciliationStatus Status,
    Guid CountedByUserId,
    string CountedByName,
    Guid WitnessUserId,
    string WitnessName,
    DateTimeOffset? ClosedAt,
    string? Notes,
    Guid? DiscrepancyId,
    string? DiscrepancyNumber);

public sealed record DiscrepancyDto(
    Guid Id,
    string Number,
    Guid ControlledDrugReconciliationId,
    string ReconciliationNumber,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    Guid MedicationConceptId,
    string MedicationName,
    decimal Variance,
    bool IsShortfall,
    ControlledDiscrepancyStatus Status,
    Guid RaisedByUserId,
    string RaisedByName,
    DateTimeOffset RaisedAt,
    Guid? OwnerUserId,
    string? OwnerName,
    Guid? ResolutionReasonItemId,
    string? ResolutionReasonName,
    string? Findings,
    string? EvidenceReference,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? EscalatedAt);

// ---- Register balance ------------------------------------------------------------------------

/// <summary>
/// The one place that computes a controlled-drug custody balance, so the register view, the
/// reconciliation and any report all agree on what "the balance at this moment" means.
/// </summary>
internal static class ControlledBalance
{
    internal static async Task<decimal> AsOfAsync(
        IApplicationDbContext dbContext,
        Guid pharmacyLocationId,
        Guid medicationProductId,
        Guid? stockLotId,
        DateTimeOffset asOf,
        CancellationToken cancellationToken)
    {
        var entries = await Slice(dbContext, pharmacyLocationId, medicationProductId, stockLotId)
            .Select(e => new { e.EntryType, e.Quantity, e.OccurredAt })
            .ToListAsync(cancellationToken);

        // Summed after materializing: a DateTimeOffset comparison against a literal does not
        // translate on the SQLite provider the tests use.
        return entries
            .Where(e => e.OccurredAt <= asOf)
            .Sum(e => e.EntryType.IsInbound() ? e.Quantity : -e.Quantity);
    }

    internal static IQueryable<ControlledDrugRegisterEntry> Slice(
        IApplicationDbContext dbContext, Guid pharmacyLocationId, Guid medicationProductId, Guid? stockLotId)
    {
        var query = dbContext.ControlledDrugRegisterEntries.AsNoTracking()
            .Where(e => e.PharmacyLocationId == pharmacyLocationId && e.MedicationProductId == medicationProductId);

        // A null lot means "the whole product at this location", not "entries with no lot": a register
        // kept per lot still has to roll up.
        return stockLotId is { } lotId ? query.Where(e => e.StockLotId == lotId) : query;
    }
}

public sealed record GetControlledRegisterQuery(
    Guid PharmacyLocationId,
    Guid MedicationProductId,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    Guid? StockLotId = null) : IQuery<Result<ControlledRegisterDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:controlled:read";
}

public sealed class GetControlledRegisterQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetControlledRegisterQuery, Result<ControlledRegisterDto>>
{
    public async Task<Result<ControlledRegisterDto>> Handle(
        GetControlledRegisterQuery request, CancellationToken cancellationToken)
    {
        if (request.PeriodEnd <= request.PeriodStart)
        {
            return Result.Failure<ControlledRegisterDto>(Error.Validation(
                "ControlledRegister.InvalidPeriod", "The period must end after it starts."));
        }

        var opening = await ControlledBalance.AsOfAsync(
            dbContext, request.PharmacyLocationId, request.MedicationProductId, request.StockLotId,
            request.PeriodStart.AddTicks(-1), cancellationToken);

        var rows = await ControlledBalance
            .Slice(dbContext, request.PharmacyLocationId, request.MedicationProductId, request.StockLotId)
            .Select(e => new
            {
                Entry = e,
                LocationName = dbContext.PharmacyLocations.Where(l => l.Id == e.PharmacyLocationId)
                    .Select(l => l.NameEn).FirstOrDefault(),
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == e.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                ProductName = dbContext.MedicationProducts.Where(p => p.Id == e.MedicationProductId)
                    .Select(p => p.BrandNameEn).FirstOrDefault(),
                LotNumber = dbContext.StockLots.Where(l => l.Id == e.StockLotId)
                    .Select(l => l.LotNumber).FirstOrDefault(),
                PerformedBy = dbContext.AppUsers.Where(u => u.Id == e.PerformedByUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                Witness = dbContext.AppUsers.Where(u => u.Id == e.WitnessUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                PatientName = dbContext.Patients.Where(p => p.Id == e.PatientId)
                    .Select(p => p.Name.FirstName + " " + p.Name.LastName).FirstOrDefault(),
                ReasonName = dbContext.ClinicalCatalogItems.Where(i => i.Id == e.ReasonItemId)
                    .Select(i => i.NameEn).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var inPeriod = rows
            .Where(r => r.Entry.OccurredAt >= request.PeriodStart && r.Entry.OccurredAt <= request.PeriodEnd)
            .OrderBy(r => r.Entry.OccurredAt)
            .ToList();

        var balance = opening;
        var entries = new List<RegisterEntryDto>();

        foreach (var row in inPeriod)
        {
            balance += row.Entry.SignedQuantity;

            entries.Add(new RegisterEntryDto(
                row.Entry.Id,
                row.Entry.PharmacyLocationId,
                row.LocationName ?? string.Empty,
                row.Entry.MedicationConceptId,
                row.MedicationName ?? string.Empty,
                row.Entry.MedicationProductId,
                row.ProductName ?? string.Empty,
                row.Entry.StockLotId,
                row.LotNumber,
                row.Entry.EntryType,
                row.Entry.Quantity,
                row.Entry.SignedQuantity,
                balance,
                row.Entry.OccurredAt,
                row.Entry.PerformedByUserId,
                row.PerformedBy ?? string.Empty,
                row.Entry.WitnessUserId,
                row.Witness,
                row.Entry.PatientId,
                row.PatientName,
                row.Entry.InventoryTransactionId,
                row.ReasonName,
                row.Entry.Notes));
        }

        return Result.Success(new ControlledRegisterDto(
            request.PharmacyLocationId,
            request.MedicationProductId,
            request.StockLotId,
            request.PeriodStart,
            request.PeriodEnd,
            opening,
            balance,
            entries));
    }
}

// ---- Reconciliation --------------------------------------------------------------------------

/// <summary>
/// Records a shift or daily count (spec §22). The expected balance is computed from the register,
/// never supplied by the caller: letting the counter type both numbers would make a variance
/// impossible to have.
/// </summary>
public sealed record RecordControlledReconciliationCommand(
    Guid PharmacyLocationId,
    Guid MedicationProductId,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    decimal CountedClosingBalance,
    Guid WitnessUserId,
    Guid? StockLotId = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:controlled:reconcile";

    public string EntityName => "ControlledDrugReconciliation";
}

public sealed class RecordControlledReconciliationCommandValidator : AbstractValidator<RecordControlledReconciliationCommand>
{
    public RecordControlledReconciliationCommandValidator()
    {
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.MedicationProductId).NotEmpty();
        RuleFor(x => x.CountedClosingBalance).GreaterThanOrEqualTo(0);
        RuleFor(x => x.WitnessUserId).NotEmpty().WithMessage("A controlled-drug count requires a witness.");
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class RecordControlledReconciliationCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider clock) : IRequestHandler<RecordControlledReconciliationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        RecordControlledReconciliationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } counterId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var product = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => p.Id == request.MedicationProductId)
            .Select(p => new { p.Id, p.MedicationConceptId })
            .FirstOrDefaultAsync(cancellationToken);

        if (product is null)
            return Result.Failure<Guid>(Error.Validation("ControlledReconciliation.InvalidProduct", "The selected product does not exist."));

        var isControlled = await dbContext.MedicationConcepts.AsNoTracking()
            .AnyAsync(c => c.Id == product.MedicationConceptId && c.IsControlled, cancellationToken);

        if (!isControlled)
        {
            return Result.Failure<Guid>(Error.Validation(
                "ControlledReconciliation.NotControlled",
                "Only a controlled medication is reconciled through the controlled-drug register."));
        }

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == request.PharmacyLocationId, cancellationToken);

        if (location is null)
            return Result.Failure<Guid>(Error.Validation("ControlledReconciliation.InvalidLocation", "The selected pharmacy location does not exist."));

        if (!location.AllowsControlledDrugs)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "ControlledReconciliation.LocationNotAuthorized",
                "This pharmacy location is not authorized to hold controlled medications."));
        }

        var witnessExists = await dbContext.AppUsers.AsNoTracking()
            .AnyAsync(u => u.Id == request.WitnessUserId && u.IsActive, cancellationToken);

        if (!witnessExists)
            return Result.Failure<Guid>(Error.Validation("ControlledReconciliation.InvalidWitness", "The specified witness does not exist."));

        var opening = await ControlledBalance.AsOfAsync(
            dbContext, request.PharmacyLocationId, request.MedicationProductId, request.StockLotId,
            request.PeriodStart.AddTicks(-1), cancellationToken);

        var expected = await ControlledBalance.AsOfAsync(
            dbContext, request.PharmacyLocationId, request.MedicationProductId, request.StockLotId,
            request.PeriodEnd, cancellationToken);

        var number = await documentNumberGenerator.GenerateAsync("CDREC", cancellationToken);

        ControlledDrugReconciliation reconciliation;

        try
        {
            reconciliation = ControlledDrugReconciliation.Create(
                number, request.PharmacyLocationId, product.MedicationConceptId, request.MedicationProductId,
                request.PeriodStart, request.PeriodEnd, opening, expected, request.CountedClosingBalance,
                counterId, request.WitnessUserId, request.StockLotId, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ControlledReconciliation.InvalidRequest", ex.Message));
        }

        await unitOfWork.Repository<ControlledDrugReconciliation>().AddAsync(reconciliation, cancellationToken);

        // A variance raises its own investigation record immediately. Leaving it to a later manual
        // step is exactly how a shortfall goes unexplained (spec §22).
        if (!reconciliation.IsBalanced)
        {
            var discrepancyNumber = await documentNumberGenerator.GenerateAsync("CDDISC", cancellationToken);

            var discrepancy = ControlledDrugDiscrepancy.Create(
                discrepancyNumber, reconciliation.Id, request.PharmacyLocationId, product.MedicationConceptId,
                reconciliation.Variance, counterId, clock.UtcNow);

            await unitOfWork.Repository<ControlledDrugDiscrepancy>().AddAsync(discrepancy, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reconciliation.Id);
    }
}

public sealed record ListControlledReconciliationsQuery(
    Guid? PharmacyLocationId = null,
    Guid? MedicationProductId = null,
    ControlledReconciliationStatus? Status = null,
    int Limit = 100) : IQuery<Result<IReadOnlyList<ReconciliationDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:controlled:read";
}

public sealed class ListControlledReconciliationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListControlledReconciliationsQuery, Result<IReadOnlyList<ReconciliationDto>>>
{
    public async Task<Result<IReadOnlyList<ReconciliationDto>>> Handle(
        ListControlledReconciliationsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ControlledDrugReconciliations.AsNoTracking();

        if (request.PharmacyLocationId is { } locationId)
            query = query.Where(r => r.PharmacyLocationId == locationId);

        if (request.MedicationProductId is { } productId)
            query = query.Where(r => r.MedicationProductId == productId);

        if (request.Status is { } status)
            query = query.Where(r => r.Status == status);

        var rows = await query
            .Take(Math.Clamp(request.Limit, 1, 500))
            .Select(r => new
            {
                Reconciliation = r,
                LocationName = dbContext.PharmacyLocations.Where(l => l.Id == r.PharmacyLocationId)
                    .Select(l => l.NameEn).FirstOrDefault(),
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == r.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                ProductName = dbContext.MedicationProducts.Where(p => p.Id == r.MedicationProductId)
                    .Select(p => p.BrandNameEn).FirstOrDefault(),
                CountedBy = dbContext.AppUsers.Where(u => u.Id == r.CountedByUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                Witness = dbContext.AppUsers.Where(u => u.Id == r.WitnessUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                Discrepancy = dbContext.ControlledDrugDiscrepancies
                    .Where(d => d.ControlledDrugReconciliationId == r.Id)
                    .Select(d => new { d.Id, d.Number })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var items = rows
            // Newest-first after materializing: SQLite cannot ORDER BY a DateTimeOffset.
            .OrderByDescending(r => r.Reconciliation.PeriodEnd)
            .Select(r => new ReconciliationDto(
                r.Reconciliation.Id,
                r.Reconciliation.Number,
                r.Reconciliation.PharmacyLocationId,
                r.LocationName ?? string.Empty,
                r.Reconciliation.MedicationConceptId,
                r.MedicationName ?? string.Empty,
                r.Reconciliation.MedicationProductId,
                r.ProductName ?? string.Empty,
                r.Reconciliation.StockLotId,
                r.Reconciliation.PeriodStart,
                r.Reconciliation.PeriodEnd,
                r.Reconciliation.OpeningBalance,
                r.Reconciliation.ExpectedClosingBalance,
                r.Reconciliation.CountedClosingBalance,
                r.Reconciliation.Variance,
                r.Reconciliation.Status,
                r.Reconciliation.CountedByUserId,
                r.CountedBy ?? string.Empty,
                r.Reconciliation.WitnessUserId,
                r.Witness ?? string.Empty,
                r.Reconciliation.ClosedAt,
                r.Reconciliation.Notes,
                r.Discrepancy?.Id,
                r.Discrepancy?.Number))
            .ToList();

        return Result.Success<IReadOnlyList<ReconciliationDto>>(items);
    }
}

public sealed record CloseControlledReconciliationCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:controlled:reconcile";

    public string EntityName => "ControlledDrugReconciliation";

    public string? EntityId => Id.ToString();
}

public sealed class CloseControlledReconciliationCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<CloseControlledReconciliationCommand, Result>
{
    public async Task<Result> Handle(CloseControlledReconciliationCommand request, CancellationToken cancellationToken)
    {
        var reconciliation = await dbContext.ControlledDrugReconciliations
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (reconciliation is null)
            return Result.Failure(Error.NotFound("ControlledReconciliation.NotFound", "The requested reconciliation does not exist."));

        var discrepancyResolved = await dbContext.ControlledDrugDiscrepancies.AsNoTracking()
            .Where(d => d.ControlledDrugReconciliationId == reconciliation.Id)
            .AllAsync(d => d.Status == ControlledDiscrepancyStatus.Resolved, cancellationToken);

        try
        {
            reconciliation.Close(clock.UtcNow, discrepancyResolved);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("ControlledReconciliation.CannotClose", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Discrepancies ---------------------------------------------------------------------------

public sealed record ListControlledDiscrepanciesQuery(
    ControlledDiscrepancyStatus? Status = null, bool OpenOnly = false, int Limit = 100)
    : IQuery<Result<IReadOnlyList<DiscrepancyDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:controlled:read";
}

public sealed class ListControlledDiscrepanciesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListControlledDiscrepanciesQuery, Result<IReadOnlyList<DiscrepancyDto>>>
{
    public async Task<Result<IReadOnlyList<DiscrepancyDto>>> Handle(
        ListControlledDiscrepanciesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ControlledDrugDiscrepancies.AsNoTracking();

        if (request.Status is { } status)
            query = query.Where(d => d.Status == status);

        if (request.OpenOnly)
            query = query.Where(d => d.Status != ControlledDiscrepancyStatus.Resolved);

        var rows = await query
            .Take(Math.Clamp(request.Limit, 1, 500))
            .Select(d => new
            {
                Discrepancy = d,
                ReconciliationNumber = dbContext.ControlledDrugReconciliations
                    .Where(r => r.Id == d.ControlledDrugReconciliationId).Select(r => r.Number).FirstOrDefault(),
                LocationName = dbContext.PharmacyLocations.Where(l => l.Id == d.PharmacyLocationId)
                    .Select(l => l.NameEn).FirstOrDefault(),
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == d.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                RaisedBy = dbContext.AppUsers.Where(u => u.Id == d.RaisedByUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                Owner = dbContext.AppUsers.Where(u => u.Id == d.OwnerUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                ReasonName = dbContext.ClinicalCatalogItems.Where(i => i.Id == d.ResolutionReasonItemId)
                    .Select(i => i.NameEn).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .OrderByDescending(r => r.Discrepancy.RaisedAt)
            .Select(r => new DiscrepancyDto(
                r.Discrepancy.Id,
                r.Discrepancy.Number,
                r.Discrepancy.ControlledDrugReconciliationId,
                r.ReconciliationNumber ?? string.Empty,
                r.Discrepancy.PharmacyLocationId,
                r.LocationName ?? string.Empty,
                r.Discrepancy.MedicationConceptId,
                r.MedicationName ?? string.Empty,
                r.Discrepancy.Variance,
                r.Discrepancy.IsShortfall,
                r.Discrepancy.Status,
                r.Discrepancy.RaisedByUserId,
                r.RaisedBy ?? string.Empty,
                r.Discrepancy.RaisedAt,
                r.Discrepancy.OwnerUserId,
                r.Owner,
                r.Discrepancy.ResolutionReasonItemId,
                r.ReasonName,
                r.Discrepancy.Findings,
                r.Discrepancy.EvidenceReference,
                r.Discrepancy.ResolvedAt,
                r.Discrepancy.EscalatedAt))
            .ToList();

        return Result.Success<IReadOnlyList<DiscrepancyDto>>(items);
    }
}

public sealed record AssignDiscrepancyOwnerCommand(Guid Id, Guid OwnerUserId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:controlled:investigate";

    public string EntityName => "ControlledDrugDiscrepancy";

    public string? EntityId => Id.ToString();
}

public sealed record EscalateDiscrepancyCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:controlled:investigate";

    public string EntityName => "ControlledDrugDiscrepancy";

    public string? EntityId => Id.ToString();
}

public sealed record ResolveDiscrepancyCommand(
    Guid Id, Guid ResolutionReasonItemId, string Findings, string? EvidenceReference = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:controlled:investigate";

    public string EntityName => "ControlledDrugDiscrepancy";

    public string? EntityId => Id.ToString();
}

public sealed class ResolveDiscrepancyCommandValidator : AbstractValidator<ResolveDiscrepancyCommand>
{
    public ResolveDiscrepancyCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ResolutionReasonItemId).NotEmpty().WithMessage("A coded resolution reason is required.");
        RuleFor(x => x.Findings).NotEmpty().MaximumLength(4000)
            .WithMessage("The investigation's findings are required.");
        RuleFor(x => x.EvidenceReference).MaximumLength(500);
    }
}

public sealed class DiscrepancyCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<AssignDiscrepancyOwnerCommand, Result>,
        IRequestHandler<EscalateDiscrepancyCommand, Result>,
        IRequestHandler<ResolveDiscrepancyCommand, Result>
{
    public async Task<Result> Handle(AssignDiscrepancyOwnerCommand request, CancellationToken cancellationToken)
    {
        var discrepancy = await LoadAsync(request.Id, cancellationToken);
        if (discrepancy is null)
            return NotFound();

        var ownerExists = await dbContext.AppUsers.AsNoTracking()
            .AnyAsync(u => u.Id == request.OwnerUserId && u.IsActive, cancellationToken);

        if (!ownerExists)
            return Result.Failure(Error.Validation("ControlledDiscrepancy.InvalidOwner", "The specified owner does not exist."));

        return await ApplyAsync(() => discrepancy.AssignOwner(request.OwnerUserId), cancellationToken);
    }

    public async Task<Result> Handle(EscalateDiscrepancyCommand request, CancellationToken cancellationToken)
    {
        var discrepancy = await LoadAsync(request.Id, cancellationToken);
        if (discrepancy is null)
            return NotFound();

        return await ApplyAsync(() => discrepancy.Escalate(clock.UtcNow), cancellationToken);
    }

    public async Task<Result> Handle(ResolveDiscrepancyCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var discrepancy = await LoadAsync(request.Id, cancellationToken);
        if (discrepancy is null)
            return NotFound();

        var reasonValid = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .AnyAsync(i => i.Id == request.ResolutionReasonItemId && i.IsActive, cancellationToken);

        if (!reasonValid)
        {
            return Result.Failure(Error.Validation(
                "ControlledDiscrepancy.InvalidReason", "The selected resolution reason is not an active reference value."));
        }

        // Who did the count that produced this variance. They may not close it (spec §47; HIS-099).
        var countedByUserId = await dbContext.ControlledDrugReconciliations.AsNoTracking()
            .Where(r => r.Id == discrepancy.ControlledDrugReconciliationId)
            .Select(r => (Guid?)r.CountedByUserId)
            .FirstOrDefaultAsync(cancellationToken);

        return await ApplyAsync(
            () => discrepancy.Resolve(
                request.ResolutionReasonItemId, request.Findings, userId, clock.UtcNow,
                request.EvidenceReference, countedByUserId),
            cancellationToken);
    }

    private Task<ControlledDrugDiscrepancy?> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.ControlledDrugDiscrepancies.FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

    private static Result NotFound() =>
        Result.Failure(Error.NotFound("ControlledDiscrepancy.NotFound", "The requested discrepancy does not exist."));

    private async Task<Result> ApplyAsync(Action mutate, CancellationToken cancellationToken)
    {
        try
        {
            mutate();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("ControlledDiscrepancy.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("ControlledDiscrepancy.InvalidRequest", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
