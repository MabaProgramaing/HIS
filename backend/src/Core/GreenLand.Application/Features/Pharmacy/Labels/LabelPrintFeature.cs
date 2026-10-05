using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Labels;

// ---- Recording a print ---------------------------------------------------------------------------

public sealed record RecordLabelPrintCommand(
    Guid DispenseId,
    Guid? DispenseLineId = null,
    Guid? PharmacyLabelTemplateId = null,
    int Copies = 1,
    bool IsReprint = false,
    Guid? ReprintReasonItemId = null,
    string? ReprintComment = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:dispense:label";

    public string EntityName => "LabelPrintRecord";
}

public sealed class RecordLabelPrintCommandValidator : AbstractValidator<RecordLabelPrintCommand>
{
    public RecordLabelPrintCommandValidator()
    {
        RuleFor(x => x.DispenseId).NotEmpty();
        RuleFor(x => x.Copies).InclusiveBetween(1, 20);
        RuleFor(x => x.ReprintComment).MaximumLength(500);
    }
}

/// <summary>
/// Records that a label was printed (spec §26), and refuses a reprint of a controlled or high-alert
/// label without a coded reason.
///
/// The class is derived from the medicine, not passed in: a cytotoxic dose gets a hazardous label
/// whoever presses the button, and letting the caller name the class would make the mandatory field
/// set a suggestion.
/// </summary>
public sealed class RecordLabelPrintCommandHandler(
    IApplicationDbContext dbContext,
    IPharmacyLabelTemplateResolver templateResolver,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IDateTimeProvider clock)
    : IRequestHandler<RecordLabelPrintCommand, Result<Guid>>
{
    /// <summary>The coded reasons a reprint may give.</summary>
    public const string ReprintReasonCatalog = "reason-label-reprint";

    public async Task<Result<Guid>> Handle(RecordLabelPrintCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Validation("Label.NoUser", "A print must be recorded by a signed-in user."));

        var dispense = await dbContext.Dispenses.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == request.DispenseId, cancellationToken);

        if (dispense is null)
            return Result.Failure<Guid>(Error.NotFound("Dispense.NotFound", "That dispense no longer exists."));

        var context = await LabelContextReader.ReadAsync(dbContext, request.DispenseId, request.DispenseLineId, cancellationToken);

        if (context is null)
            return Result.Failure<Guid>(Error.NotFound("Dispense.NoLines", "That dispense has no lines to label."));

        var facilityId = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == dispense.PharmacyLocationId)
            .Select(l => dbContext.Warehouses.Where(w => w.Id == l.WarehouseId).Select(w => w.FacilityId).FirstOrDefault())
            .FirstOrDefaultAsync(cancellationToken);

        var template = request.PharmacyLabelTemplateId is { } templateId
            ? await dbContext.PharmacyLabelTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == templateId, cancellationToken)
            : await templateResolver.ResolveAsync(context.LabelClass, facilityId, cancellationToken);

        if (template is null)
        {
            return Result.Failure<Guid>(Error.NotFound(
                "LabelTemplate.NotConfigured",
                $"No label template is configured for {context.LabelClass}."));
        }

        if (template.LabelClass != context.LabelClass)
        {
            return Result.Failure<Guid>(Error.Validation(
                "LabelTemplate.WrongClass",
                $"That template prints {template.LabelClass} labels; this dispense needs {context.LabelClass}."));
        }

        // A reprint is a fact about the history, not something the caller declares: a second print
        // of the same label is a reprint whether or not the button said so, which is what keeps a
        // controlled or high-alert reprint from skipping its reason by calling itself a first print.
        var alreadyPrinted = await dbContext.LabelPrintRecords.AsNoTracking()
            .AnyAsync(r => r.DispenseId == dispense.Id && r.DispenseLineId == request.DispenseLineId, cancellationToken);
        var isReprint = request.IsReprint || alreadyPrinted;

        if (isReprint && request.ReprintReasonItemId is { } reasonItemId)
        {
            var reasonValid = await dbContext.ClinicalCatalogItems.AsNoTracking()
                .AnyAsync(
                    i => i.Id == reasonItemId
                         && i.IsActive
                         && dbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == ReprintReasonCatalog),
                    cancellationToken);

            if (!reasonValid)
                return Result.Failure<Guid>(Error.Validation("Label.InvalidReprintReason", "The selected reason is not a label reprint reason."));
        }

        LabelPrintRecord record;

        try
        {
            record = LabelPrintRecord.Record(
                template.Id,
                context.LabelClass,
                dispense.Id,
                request.DispenseLineId,
                dispense.PharmacyLocationId,
                request.Copies,
                isReprint,
                PharmacyLabelTemplate.ReprintNeedsReason(context.LabelClass, context.IsHighAlert),
                request.ReprintReasonItemId,
                request.ReprintComment,
                userId,
                clock.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Label.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Label.ReprintReasonRequired", ex.Message));
        }

        dbContext.LabelPrintRecords.Add(record);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(record.Id);
    }
}

// ---- Reading the print history --------------------------------------------------------------------

public sealed record LabelPrintHistoryQuery(Guid? DispenseId = null, bool ReprintsOnly = false, int Limit = 100)
    : IQuery<Result<IReadOnlyList<LabelPrintRecordDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dispense:label";
}

public sealed class LabelPrintHistoryQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<LabelPrintHistoryQuery, Result<IReadOnlyList<LabelPrintRecordDto>>>
{
    public async Task<Result<IReadOnlyList<LabelPrintRecordDto>>> Handle(
        LabelPrintHistoryQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LabelPrintRecords.AsNoTracking();

        if (request.DispenseId is { } dispenseId)
            query = query.Where(r => r.DispenseId == dispenseId);

        if (request.ReprintsOnly)
            query = query.Where(r => r.IsReprint);

        var rows = await (
            from record in query
            join dispense in dbContext.Dispenses.AsNoTracking() on record.DispenseId equals dispense.Id
            join template in dbContext.PharmacyLabelTemplates.AsNoTracking() on record.PharmacyLabelTemplateId equals template.Id
            select new { record, dispense.Number, template.Code })
            .Take(request.Limit <= 0 ? 100 : request.Limit)
            .ToListAsync(cancellationToken);

        var reasonIds = rows.Select(r => r.record.ReprintReasonItemId).OfType<Guid>().Distinct().ToList();
        var reasons = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => reasonIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var userIds = rows.Select(r => r.record.PrintedByUserId).Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name.FullName, cancellationToken);

        var dtos = rows
            .OrderByDescending(r => r.record.PrintedAt)
            .Select(r => new LabelPrintRecordDto(
                r.record.Id,
                r.record.PharmacyLabelTemplateId,
                r.Code,
                r.record.LabelClass,
                r.record.DispenseId,
                r.Number,
                r.record.DispenseLineId,
                r.record.Copies,
                r.record.IsReprint,
                r.record.ReprintReasonItemId,
                r.record.ReprintReasonItemId is { } reasonId ? reasons.GetValueOrDefault(reasonId) : null,
                r.record.ReprintComment,
                r.record.PrintedByUserId,
                users.GetValueOrDefault(r.record.PrintedByUserId),
                r.record.PrintedAt))
            .ToList();

        return Result.Success<IReadOnlyList<LabelPrintRecordDto>>(dtos);
    }
}

// ---- Barcode mismatch --------------------------------------------------------------------------

public sealed record LabelMismatchDto(
    bool Matches,
    LabelMismatchRisk Risk,
    bool IsHardStop,
    PharmacyLabelClass LabelClass,
    string? ExpectedSerial,
    string ScannedCode,
    string? MedicationGenericName,
    string? PatientName,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Checks a scanned code against the line the person is working on (spec §26; HIS-067's handheld).
///
/// The answer is not just yes or no: it carries how hard the mismatch should stop them. A low-risk
/// mismatch warns, because blocking every scan of a paracetamol label that came off the wrong
/// printer teaches people to click through warnings. A high-risk one — controlled, hazardous, IV
/// admixture, or anything the medicine flags as high-alert — is a hard stop, and the page is told so
/// rather than deciding for itself.
/// </summary>
public sealed record CheckLabelScanQuery(Guid DispenseLineId, string ScannedCode)
    : IQuery<Result<LabelMismatchDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dispense:label";
}

public sealed class CheckLabelScanQueryValidator : AbstractValidator<CheckLabelScanQuery>
{
    public CheckLabelScanQueryValidator()
    {
        RuleFor(x => x.DispenseLineId).NotEmpty();
        RuleFor(x => x.ScannedCode).NotEmpty().MaximumLength(256);
    }
}

public sealed class CheckLabelScanQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<CheckLabelScanQuery, Result<LabelMismatchDto>>
{
    public async Task<Result<LabelMismatchDto>> Handle(CheckLabelScanQuery request, CancellationToken cancellationToken)
    {
        var line = await dbContext.DispenseLines.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == request.DispenseLineId, cancellationToken);

        if (line is null)
            return Result.Failure<LabelMismatchDto>(Error.NotFound("DispenseLine.NotFound", "That dispense line no longer exists."));

        var context = await LabelContextReader.ReadAsync(dbContext, line.DispenseId, line.Id, cancellationToken);

        if (context is null)
            return Result.Failure<LabelMismatchDto>(Error.NotFound("Dispense.NotFound", "That dispense no longer exists."));

        var lineIds = await dbContext.DispenseLines.AsNoTracking()
            .Where(l => l.DispenseId == line.DispenseId)
            .Select(l => l.Id)
            .ToListAsync(cancellationToken);

        var ordinal = lineIds.OrderBy(id => id).ToList().IndexOf(line.Id) + 1;
        var expectedSerial = $"{context.DispenseNumber}/{ordinal:D2}";

        // A scanner may hand back the whole GS1 payload, the element string, or the bare serial.
        var scanned = request.ScannedCode.Trim();
        var matches = scanned.Contains(expectedSerial, StringComparison.OrdinalIgnoreCase);

        var risk = PharmacyLabelTemplate.MismatchRisk(context.LabelClass, context.IsHighAlert);
        var warnings = new List<string>();

        if (!matches)
        {
            warnings.Add(risk is LabelMismatchRisk.High
                ? "The scanned label is not this line. Stop: this product class does not allow an override."
                : "The scanned label is not this line.");
        }

        if (context.IsHighAlert)
            warnings.Add("High-alert medication.");

        if (context.IsControlled)
            warnings.Add("Controlled drug.");

        return Result.Success(new LabelMismatchDto(
            matches,
            risk,
            !matches && risk is LabelMismatchRisk.High,
            context.LabelClass,
            expectedSerial,
            scanned,
            context.MedicationGenericName,
            context.PatientName,
            warnings));
    }
}

/// <summary>
/// The properties of a dispense (or one of its lines) that decide its label class and how hard a
/// mismatch stops the scanner. One reader so the print audit, the mismatch check and any future
/// renderer agree about what kind of label this is.
/// </summary>
internal static class LabelContextReader
{
    internal sealed record Context(
        string DispenseNumber,
        PharmacyLabelClass LabelClass,
        bool IsHighAlert,
        bool IsControlled,
        bool IsHazardous,
        string? MedicationGenericName,
        string? PatientName);

    internal static async Task<Context?> ReadAsync(
        IApplicationDbContext dbContext, Guid dispenseId, Guid? dispenseLineId, CancellationToken cancellationToken)
    {
        var dispense = await (
            from d in dbContext.Dispenses.AsNoTracking()
            join patient in dbContext.Patients.AsNoTracking() on d.PatientId equals patient.Id
            join location in dbContext.PharmacyLocations.AsNoTracking() on d.PharmacyLocationId equals location.Id
            where d.Id == dispenseId
            select new { d.Number, PatientName = patient.Name, location.ServiceType })
            .FirstOrDefaultAsync(cancellationToken);

        if (dispense is null)
            return null;

        var lines = await (
            from line in dbContext.DispenseLines.AsNoTracking()
            join concept in dbContext.MedicationConcepts.AsNoTracking() on line.MedicationConceptId equals concept.Id
            where line.DispenseId == dispenseId && (dispenseLineId == null || line.Id == dispenseLineId)
            select new { concept.GenericNameEn, concept.IsHighAlert, concept.IsControlled, concept.IsHazardous })
            .ToListAsync(cancellationToken);

        if (lines.Count == 0)
            return null;

        var isHazardous = lines.Any(l => l.IsHazardous);
        var isControlled = lines.Any(l => l.IsControlled);
        var isHighAlert = lines.Any(l => l.IsHighAlert);

        // Compounded and IV-admixture labels belong to preparations, which carry their own record;
        // a plain dispense line is neither, and saying so here beats guessing from the dose form.
        var labelClass = LabelClassRules.ForLine(
            isHazardous,
            isControlled,
            isCompounded: false,
            isIvAdmixture: false,
            isOutpatient: dispense.ServiceType is PharmacyServiceType.Outpatient);

        return new Context(
            dispense.Number,
            labelClass,
            isHighAlert,
            isControlled,
            isHazardous,
            lines.Count == 1 ? lines[0].GenericNameEn : null,
            dispense.PatientName.FullName);
    }
}
