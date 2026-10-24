using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Compounding;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record PreparationLabValueDto(
    Guid Id,
    Guid? LaboratoryResultId,
    string TestName,
    decimal? NumericValue,
    string? TextValue,
    string? Unit,
    DateTimeOffset? ObservedAt,
    bool IsAbnormal);

public sealed record PreparationClinicalContextDto(
    Guid Id,
    Guid CompoundingOrderId,
    decimal? HeightCm,
    decimal? WeightKg,
    DateTimeOffset? MeasuredAt,
    Guid? SourceVitalSignsId,
    decimal? BodySurfaceAreaM2,
    Guid? BsaFormulaItemId,
    string? BsaFormulaName,
    Guid? VerifiedByUserId,
    string? VerifiedByName,
    DateTimeOffset? VerifiedAt,
    bool IsVerified,
    string? Notes,
    IReadOnlyList<PreparationLabValueDto> LabValues);

public sealed record PreparationSafetyCheckDto(
    Guid Id,
    Guid SafetyCheckItemId,
    string SafetyCheckName,
    SafetyCheckStatus Status,
    bool IsMandatory,
    Guid? ConfirmedByUserId,
    string? ConfirmedByName,
    DateTimeOffset? ConfirmedAt,
    string? Notes);

/// <summary>What the chart currently holds, offered for import rather than retyping (spec §35).</summary>
public sealed record ChartParametersDto(
    Guid? VitalSignsId,
    decimal? HeightCm,
    decimal? WeightKg,
    DateTimeOffset? RecordedAt,
    IReadOnlyList<PreparationLabValueDto> RecentLabValues);

// ---- Reading the clinical context --------------------------------------------------------------

public sealed record GetPreparationClinicalContextQuery(Guid CompoundingOrderId)
    : IQuery<Result<PreparationClinicalContextDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

internal static class ClinicalContextReader
{
    internal static async Task<PreparationClinicalContextDto?> BuildAsync(
        IApplicationDbContext dbContext, Guid compoundingOrderId, CancellationToken cancellationToken)
    {
        var context = await dbContext.PreparationClinicalContexts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CompoundingOrderId == compoundingOrderId, cancellationToken);

        if (context is null)
            return null;

        var labs = await dbContext.PreparationLabValues.AsNoTracking()
            .Where(v => v.PreparationClinicalContextId == context.Id)
            .ToListAsync(cancellationToken);

        var formulaName = context.BsaFormulaItemId is { } formulaId
            ? await dbContext.ClinicalCatalogItems.AsNoTracking()
                .Where(i => i.Id == formulaId).Select(i => i.NameEn).FirstOrDefaultAsync(cancellationToken)
            : null;

        var verifierName = context.VerifiedByUserId is { } verifierId
            ? await dbContext.AppUsers.AsNoTracking()
                .Where(u => u.Id == verifierId)
                .Select(u => u.Name.FirstName + " " + u.Name.LastName)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        return new PreparationClinicalContextDto(
            context.Id,
            context.CompoundingOrderId,
            context.HeightCm,
            context.WeightKg,
            context.MeasuredAt,
            context.SourceVitalSignsId,
            context.BodySurfaceAreaM2,
            context.BsaFormulaItemId,
            formulaName,
            context.VerifiedByUserId,
            verifierName,
            context.VerifiedAt,
            context.IsVerified,
            context.Notes,
            labs.OrderBy(v => v.TestName)
                .Select(v => new PreparationLabValueDto(
                    v.Id, v.LaboratoryResultId, v.TestName, v.NumericValue, v.TextValue, v.Unit,
                    v.ObservedAt, v.IsAbnormal))
                .ToList());
    }
}

public sealed class GetPreparationClinicalContextQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPreparationClinicalContextQuery, Result<PreparationClinicalContextDto>>
{
    public async Task<Result<PreparationClinicalContextDto>> Handle(
        GetPreparationClinicalContextQuery request, CancellationToken cancellationToken)
    {
        var dto = await ClinicalContextReader.BuildAsync(dbContext, request.CompoundingOrderId, cancellationToken);

        return dto is null
            ? Result.Failure<PreparationClinicalContextDto>(Error.NotFound(
                "PreparationClinicalContext.NotFound", "No patient parameters have been recorded for this order."))
            : Result.Success(dto);
    }
}

/// <summary>
/// The chart values available for import (spec §35: "patient parameters ... are imported with
/// timestamps"). Read-only, and deliberately not written anywhere: the pharmacist chooses what to
/// carry onto the preparation, and the import stamps the time the reading was taken rather than the
/// time it was copied.
/// </summary>
public sealed record GetChartParametersQuery(Guid PatientId, int LabLimit = 10)
    : IQuery<Result<ChartParametersDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

public sealed class GetChartParametersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetChartParametersQuery, Result<ChartParametersDto>>
{
    public async Task<Result<ChartParametersDto>> Handle(
        GetChartParametersQuery request, CancellationToken cancellationToken)
    {
        // Materialized before ordering: SQLite cannot ORDER BY a DateTimeOffset.
        var vitals = await dbContext.VitalSigns.AsNoTracking()
            .Where(v => v.PatientId == request.PatientId && (v.WeightKg != null || v.HeightCm != null) && v.EnteredInErrorAt == null)
            .Select(v => new { v.Id, v.HeightCm, v.WeightKg, v.RecordedAt })
            .ToListAsync(cancellationToken);

        var latest = vitals.OrderByDescending(v => v.RecordedAt).FirstOrDefault();

        var results = await dbContext.LaboratoryResults.AsNoTracking()
            .Where(r => r.PatientId == request.PatientId && r.Status == LaboratoryResultStatus.Final)
            .Select(r => new
            {
                r.Id,
                r.TestName,
                r.NumericResult,
                r.TextResult,
                r.Unit,
                r.ResultedAt,
                r.AbnormalFlag,
            })
            .ToListAsync(cancellationToken);

        var labs = results
            .OrderByDescending(r => r.ResultedAt ?? DateTimeOffset.MinValue)
            .Take(Math.Clamp(request.LabLimit, 1, 50))
            .Select(r => new PreparationLabValueDto(
                Guid.Empty, r.Id, r.TestName, r.NumericResult, r.TextResult, r.Unit, r.ResultedAt, r.AbnormalFlag))
            .ToList();

        return Result.Success(new ChartParametersDto(
            latest?.Id, latest?.HeightCm, latest?.WeightKg, latest?.RecordedAt, labs));
    }
}

// ---- Recording and verifying the clinical context ----------------------------------------------

public sealed record PreparationLabValueInput(
    string TestName,
    decimal? NumericValue = null,
    string? TextValue = null,
    string? Unit = null,
    DateTimeOffset? ObservedAt = null,
    bool IsAbnormal = false,
    Guid? LaboratoryResultId = null,
    Guid? LabTestDefinitionId = null);

/// <summary>
/// Records the patient parameters a hazardous or nutrition batch will be dosed against (spec §35).
/// Recording them always clears any earlier verification -- a pharmacist verified the numbers they
/// saw, not whatever replaced them.
/// </summary>
public sealed record RecordPreparationParametersCommand(
    Guid CompoundingOrderId,
    decimal? HeightCm,
    decimal? WeightKg,
    DateTimeOffset? MeasuredAt,
    Guid? SourceVitalSignsId,
    decimal? BodySurfaceAreaM2,
    Guid? BsaFormulaItemId,
    IReadOnlyList<PreparationLabValueInput> LabValues,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:prepare";

    public string EntityName => "PreparationClinicalContext";

    public string? EntityId => CompoundingOrderId.ToString();
}

public sealed class RecordPreparationParametersCommandValidator : AbstractValidator<RecordPreparationParametersCommand>
{
    public RecordPreparationParametersCommandValidator()
    {
        RuleFor(x => x.CompoundingOrderId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleForEach(x => x.LabValues).ChildRules(lab =>
        {
            lab.RuleFor(l => l.TestName).NotEmpty().MaximumLength(200);
            lab.RuleFor(l => l.Unit).MaximumLength(64);
            lab.RuleFor(l => l.TextValue).MaximumLength(500);
        });
    }
}

public sealed class RecordPreparationParametersCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RecordPreparationParametersCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        RecordPreparationParametersCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.CompoundingOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.CompoundingOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<Guid>(Error.NotFound("CompoundingOrder.NotFound", "The requested compounding order does not exist."));

        if (order.Status is CompoundingOrderStatus.Completed or CompoundingOrderStatus.Cancelled)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "PreparationClinicalContext.OrderClosed",
                $"A compounding order in status '{order.Status}' no longer accepts patient parameters."));
        }

        if (request.BsaFormulaItemId is { } formulaId)
        {
            var formulaValid = await dbContext.ClinicalCatalogItems.AsNoTracking()
                .AnyAsync(i => i.Id == formulaId && i.IsActive, cancellationToken);

            if (!formulaValid)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "PreparationClinicalContext.InvalidBsaFormula", "The selected body surface area formula is not a valid catalog entry."));
            }
        }

        var context = await dbContext.PreparationClinicalContexts
            .FirstOrDefaultAsync(c => c.CompoundingOrderId == request.CompoundingOrderId, cancellationToken);

        if (context is null)
        {
            context = PreparationClinicalContext.Create(request.CompoundingOrderId);
            await unitOfWork.Repository<PreparationClinicalContext>().AddAsync(context, cancellationToken);
        }

        try
        {
            context.RecordParameters(
                request.HeightCm, request.WeightKg, request.MeasuredAt, request.SourceVitalSignsId,
                request.BodySurfaceAreaM2, request.BsaFormulaItemId, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PreparationClinicalContext.InvalidRequest", ex.Message));
        }

        // Lab values are rewritten delete-then-insert with a save between: soft delete turns a removal
        // into an update, so old and new rows would otherwise collide inside one batch.
        var existing = await dbContext.PreparationLabValues
            .Where(v => v.PreparationClinicalContextId == context.Id)
            .ToListAsync(cancellationToken);

        dbContext.PreparationLabValues.RemoveRange(existing);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            foreach (var input in request.LabValues)
            {
                dbContext.PreparationLabValues.Add(PreparationLabValue.Create(
                    context.Id, input.TestName, input.NumericValue, input.TextValue, input.Unit,
                    input.ObservedAt, input.IsAbnormal, input.LaboratoryResultId, input.LabTestDefinitionId));
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PreparationLabValue.InvalidRequest", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(context.Id);
    }
}

public sealed record VerifyPreparationParametersCommand(Guid CompoundingOrderId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:prepare";

    public string EntityName => "PreparationClinicalContext";

    public string? EntityId => CompoundingOrderId.ToString();
}

public sealed class VerifyPreparationParametersCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<VerifyPreparationParametersCommand, Result>
{
    public async Task<Result> Handle(VerifyPreparationParametersCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var context = await dbContext.PreparationClinicalContexts
            .FirstOrDefaultAsync(c => c.CompoundingOrderId == request.CompoundingOrderId, cancellationToken);

        if (context is null)
        {
            return Result.Failure(Error.NotFound(
                "PreparationClinicalContext.NotFound", "No patient parameters have been recorded for this order."));
        }

        try
        {
            context.Verify(userId, clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PreparationClinicalContext.NothingToVerify", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Hazardous handling checklist --------------------------------------------------------------

public sealed record ListPreparationSafetyChecksQuery(Guid CompoundingOrderId)
    : IQuery<Result<IReadOnlyList<PreparationSafetyCheckDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

internal static class SafetyCheckReader
{
    internal static async Task<List<PreparationSafetyCheckDto>> BuildAsync(
        IApplicationDbContext dbContext, Guid compoundingOrderId, CancellationToken cancellationToken)
    {
        var checks = await dbContext.PreparationSafetyChecks.AsNoTracking()
            .Where(c => c.CompoundingOrderId == compoundingOrderId)
            .Select(c => new
            {
                Check = c,
                Name = dbContext.ClinicalCatalogItems.Where(i => i.Id == c.SafetyCheckItemId)
                    .Select(i => i.NameEn).FirstOrDefault(),
                ConfirmedByName = dbContext.AppUsers.Where(u => u.Id == c.ConfirmedByUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return checks
            .OrderByDescending(c => c.Check.IsMandatory)
            .ThenBy(c => c.Name)
            .Select(c => new PreparationSafetyCheckDto(
                c.Check.Id,
                c.Check.SafetyCheckItemId,
                c.Name ?? string.Empty,
                c.Check.Status,
                c.Check.IsMandatory,
                c.Check.ConfirmedByUserId,
                c.ConfirmedByName,
                c.Check.ConfirmedAt,
                c.Check.Notes))
            .ToList();
    }
}

public sealed class ListPreparationSafetyChecksQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPreparationSafetyChecksQuery, Result<IReadOnlyList<PreparationSafetyCheckDto>>>
{
    public async Task<Result<IReadOnlyList<PreparationSafetyCheckDto>>> Handle(
        ListPreparationSafetyChecksQuery request, CancellationToken cancellationToken)
    {
        var rows = await SafetyCheckReader.BuildAsync(dbContext, request.CompoundingOrderId, cancellationToken);

        return Result.Success<IReadOnlyList<PreparationSafetyCheckDto>>(rows);
    }
}

public sealed record AnswerSafetyCheckCommand(Guid Id, SafetyCheckStatus Status, string? Notes = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:prepare";

    public string EntityName => "PreparationSafetyCheck";

    public string? EntityId => Id.ToString();
}

public sealed class AnswerSafetyCheckCommandValidator : AbstractValidator<AnswerSafetyCheckCommand>
{
    public AnswerSafetyCheckCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Status).IsInEnum().NotEqual(SafetyCheckStatus.Pending);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class AnswerSafetyCheckCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<AnswerSafetyCheckCommand, Result>
{
    public async Task<Result> Handle(AnswerSafetyCheckCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var check = await dbContext.PreparationSafetyChecks.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (check is null)
            return Result.Failure(Error.NotFound("PreparationSafetyCheck.NotFound", "The requested checklist item does not exist."));

        try
        {
            check.Answer(request.Status, userId, clock.UtcNow, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("PreparationSafetyCheck.InvalidAnswer", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

/// <summary>
/// Builds the containment checklist for a hazardous compounding order from the
/// "preparation-safety-check" catalog. Called when the order is created, so the checklist a site
/// configured is the checklist that appears -- there is no code-side list to keep in step.
/// </summary>
internal static class SafetyChecklistBuilder
{
    internal static async Task AddChecklistAsync(
        IApplicationDbContext dbContext, Guid compoundingOrderId, CancellationToken cancellationToken)
    {
        var items = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => i.IsActive && dbContext.ClinicalCatalogs
                .Any(c => c.Id == i.CatalogId && c.Code == "preparation-safety-check"))
            .Select(i => i.Id)
            .ToListAsync(cancellationToken);

        foreach (var itemId in items)
            dbContext.PreparationSafetyChecks.Add(PreparationSafetyCheck.Create(compoundingOrderId, itemId, isMandatory: true));
    }
}
