using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.ClinicalPharmacy;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record InterventionDto(
    Guid Id,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    Guid? EncounterId,
    Guid? PharmacyOrderId,
    string? MedicationDisplay,
    Guid? MedicationConceptId,
    string? MedicationName,
    InterventionType InterventionType,
    VerificationIssueSeverity Severity,
    string Recommendation,
    Guid PharmacistUserId,
    string PharmacistName,
    DateTimeOffset RaisedAt,
    Guid? PrescriberUserId,
    string? PrescriberName,
    InterventionOutcome Outcome,
    string? PrescriberResponse,
    DateTimeOffset? RespondedAt,
    string? Notes);

/// <summary>
/// Intervention reporting (spec §32, §46.2). Acceptance rate counts only interventions that actually
/// reached a clinical decision -- a pending or withdrawn one is in neither numerator nor denominator,
/// so the rate cannot be inflated by leaving recommendations unanswered.
///
/// There is deliberately no cost-avoidance figure: the spec forbids claiming financial savings
/// without a defined methodology.
/// </summary>
public sealed record InterventionStatisticsDto(
    int Total,
    int Pending,
    int Accepted,
    int Rejected,
    int Decided,
    decimal? AcceptanceRate,
    IReadOnlyList<InterventionTypeCountDto> ByType);

public sealed record InterventionTypeCountDto(InterventionType InterventionType, int Count, int Accepted);

// ---- Queries ---------------------------------------------------------------------------------

public sealed record ListInterventionsQuery(
    Guid? PatientId = null,
    Guid? PharmacyOrderId = null,
    InterventionOutcome? Outcome = null,
    InterventionType? InterventionType = null,
    bool PendingOnly = false,
    int Limit = 100) : IQuery<Result<IReadOnlyList<InterventionDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:interventions:read";
}

internal static class InterventionReader
{
    internal static async Task<List<InterventionDto>> BuildAsync(
        IApplicationDbContext dbContext, IQueryable<ClinicalPharmacyIntervention> query, CancellationToken cancellationToken)
    {
        var rows = await query
            .Select(i => new
            {
                Intervention = i,
                Patient = dbContext.Patients.Where(p => p.Id == i.PatientId)
                    .Select(p => new { p.Mrn, p.Name.FirstName, p.Name.LastName }).FirstOrDefault(),
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == i.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                OrderDisplay = dbContext.PharmacyOrders.Where(o => o.Id == i.PharmacyOrderId)
                    .Select(o => o.MedicationDisplay).FirstOrDefault(),
                Pharmacist = dbContext.AppUsers.Where(u => u.Id == i.PharmacistUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                Prescriber = dbContext.AppUsers.Where(u => u.Id == i.PrescriberUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return rows
            // Newest-first after materializing: SQLite cannot ORDER BY a DateTimeOffset.
            .OrderByDescending(r => r.Intervention.RaisedAt)
            .Select(r => new InterventionDto(
                r.Intervention.Id,
                r.Intervention.PatientId,
                r.Patient is null ? string.Empty : $"{r.Patient.FirstName} {r.Patient.LastName}",
                r.Patient?.Mrn,
                r.Intervention.EncounterId,
                r.Intervention.PharmacyOrderId,
                r.OrderDisplay,
                r.Intervention.MedicationConceptId,
                r.MedicationName,
                r.Intervention.InterventionType,
                r.Intervention.Severity,
                r.Intervention.Recommendation,
                r.Intervention.PharmacistUserId,
                r.Pharmacist ?? string.Empty,
                r.Intervention.RaisedAt,
                r.Intervention.PrescriberUserId,
                r.Prescriber,
                r.Intervention.Outcome,
                r.Intervention.PrescriberResponse,
                r.Intervention.RespondedAt,
                r.Intervention.Notes))
            .ToList();
    }
}

public sealed class ListInterventionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListInterventionsQuery, Result<IReadOnlyList<InterventionDto>>>
{
    public async Task<Result<IReadOnlyList<InterventionDto>>> Handle(
        ListInterventionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ClinicalPharmacyInterventions.AsNoTracking();

        if (request.PatientId is { } patientId)
            query = query.Where(i => i.PatientId == patientId);

        if (request.PharmacyOrderId is { } orderId)
            query = query.Where(i => i.PharmacyOrderId == orderId);

        if (request.Outcome is { } outcome)
            query = query.Where(i => i.Outcome == outcome);

        if (request.InterventionType is { } type)
            query = query.Where(i => i.InterventionType == type);

        if (request.PendingOnly)
            query = query.Where(i => i.Outcome == InterventionOutcome.Pending);

        var rows = await InterventionReader.BuildAsync(
            dbContext, query.Take(Math.Clamp(request.Limit, 1, 500)), cancellationToken);

        return Result.Success<IReadOnlyList<InterventionDto>>(rows);
    }
}

public sealed record GetInterventionStatisticsQuery(DateOnly? FromDate = null, DateOnly? ToDate = null)
    : IQuery<Result<InterventionStatisticsDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:interventions:read";
}

public sealed class GetInterventionStatisticsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetInterventionStatisticsQuery, Result<InterventionStatisticsDto>>
{
    public async Task<Result<InterventionStatisticsDto>> Handle(
        GetInterventionStatisticsQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.ClinicalPharmacyInterventions.AsNoTracking()
            .Select(i => new { i.RaisedAt, i.Outcome, i.InterventionType })
            .ToListAsync(cancellationToken);

        // Date filtering after materializing: a DateTimeOffset comparison against a literal does not
        // translate on the SQLite provider the tests use.
        var window = rows.AsEnumerable();

        if (request.FromDate is { } from)
        {
            var fromAt = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            window = window.Where(r => r.RaisedAt >= fromAt);
        }

        if (request.ToDate is { } to)
        {
            var toAt = new DateTimeOffset(to.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
            window = window.Where(r => r.RaisedAt <= toAt);
        }

        var scoped = window.ToList();

        var accepted = scoped.Count(r => r.Outcome is InterventionOutcome.Accepted or InterventionOutcome.AcceptedWithModification);
        var rejected = scoped.Count(r => r.Outcome is InterventionOutcome.Rejected);
        var decided = accepted + rejected;

        var byType = scoped
            .GroupBy(r => r.InterventionType)
            .Select(g => new InterventionTypeCountDto(
                g.Key,
                g.Count(),
                g.Count(r => r.Outcome is InterventionOutcome.Accepted or InterventionOutcome.AcceptedWithModification)))
            .OrderByDescending(t => t.Count)
            .ToList();

        return Result.Success(new InterventionStatisticsDto(
            scoped.Count,
            scoped.Count(r => r.Outcome is InterventionOutcome.Pending),
            accepted,
            rejected,
            decided,
            // Null rather than zero when nothing has been decided: an acceptance rate of "0%" would
            // read as rejection, which is not what an empty denominator means.
            decided == 0 ? null : Math.Round(accepted * 100m / decided, 1),
            byType));
    }
}

// ---- Commands --------------------------------------------------------------------------------

public sealed record RecordInterventionCommand(
    Guid PatientId,
    InterventionType InterventionType,
    VerificationIssueSeverity Severity,
    string Recommendation,
    Guid? EncounterId = null,
    Guid? PharmacyOrderId = null,
    Guid? MedicationConceptId = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:interventions:record";

    public string EntityName => "ClinicalPharmacyIntervention";
}

public sealed class RecordInterventionCommandValidator : AbstractValidator<RecordInterventionCommand>
{
    public RecordInterventionCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.InterventionType).IsInEnum();
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.Recommendation).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class RecordInterventionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RecordInterventionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordInterventionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } pharmacistId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var patientExists = await dbContext.Patients.AsNoTracking()
            .AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.Validation("Intervention.InvalidPatient", "The specified patient does not exist."));

        Guid? encounterId = request.EncounterId;
        Guid? prescriberId = null;

        // Deriving the encounter and prescriber from the order keeps the intervention attached to the
        // right episode of care without the caller having to restate it (spec §32).
        if (request.PharmacyOrderId is { } orderId)
        {
            var order = await dbContext.PharmacyOrders.AsNoTracking()
                .Where(o => o.Id == orderId)
                .Select(o => new { o.PatientId, o.EncounterId, o.MedicationOrderId })
                .FirstOrDefaultAsync(cancellationToken);

            if (order is null)
                return Result.Failure<Guid>(Error.Validation("Intervention.InvalidOrder", "The specified pharmacy order does not exist."));

            if (order.PatientId != request.PatientId)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "Intervention.OrderPatientMismatch", "That order belongs to a different patient."));
            }

            encounterId ??= order.EncounterId;

            prescriberId = await dbContext.MedicationOrders.AsNoTracking()
                .Where(m => m.Id == order.MedicationOrderId)
                .Select(m => (Guid?)m.PrescriberId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (request.MedicationConceptId is { } conceptId)
        {
            var conceptExists = await dbContext.MedicationConcepts.AsNoTracking()
                .AnyAsync(c => c.Id == conceptId, cancellationToken);

            if (!conceptExists)
                return Result.Failure<Guid>(Error.Validation("Intervention.InvalidMedication", "The specified medication does not exist."));
        }

        ClinicalPharmacyIntervention intervention;

        try
        {
            intervention = ClinicalPharmacyIntervention.Create(
                request.PatientId, request.InterventionType, request.Severity, request.Recommendation,
                pharmacistId, clock.UtcNow, encounterId, request.PharmacyOrderId, request.MedicationConceptId,
                prescriberId, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Intervention.InvalidRequest", ex.Message));
        }

        await unitOfWork.Repository<ClinicalPharmacyIntervention>().AddAsync(intervention, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(intervention.Id);
    }
}

public sealed record RecordInterventionOutcomeCommand(
    Guid Id, InterventionOutcome Outcome, string? PrescriberResponse)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:interventions:record";

    public string EntityName => "ClinicalPharmacyIntervention";

    public string? EntityId => Id.ToString();
}

public sealed class RecordInterventionOutcomeCommandValidator : AbstractValidator<RecordInterventionOutcomeCommand>
{
    public RecordInterventionOutcomeCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Outcome).IsInEnum().NotEqual(InterventionOutcome.Pending)
            .WithMessage("An outcome must resolve the intervention.");
        RuleFor(x => x.PrescriberResponse).MaximumLength(2000);
        RuleFor(x => x.PrescriberResponse).NotEmpty().When(x => x.Outcome is InterventionOutcome.Rejected)
            .WithMessage("A rejected recommendation requires the prescriber's reason.");
    }
}

public sealed class RecordInterventionOutcomeCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RecordInterventionOutcomeCommand, Result>
{
    public async Task<Result> Handle(RecordInterventionOutcomeCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var intervention = await dbContext.ClinicalPharmacyInterventions
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (intervention is null)
            return Result.Failure(Error.NotFound("Intervention.NotFound", "The requested intervention does not exist."));

        try
        {
            if (request.Outcome is InterventionOutcome.Withdrawn)
                intervention.Withdraw(clock.UtcNow, userId);
            else
                intervention.RecordOutcome(request.Outcome, request.PrescriberResponse, userId, clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Intervention.AlreadyResolved", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Intervention.InvalidOutcome", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
