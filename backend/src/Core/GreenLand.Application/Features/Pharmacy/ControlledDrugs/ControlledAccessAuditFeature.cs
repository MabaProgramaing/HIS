using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.ControlledDrugs;

// ---- Enhanced audit: reads, not only writes (spec §22, §47; HIS-090) ---------------------------
//
// The ordinary action audit records mutations, which means it never sees the event a diversion
// investigation actually wants: who pulled the whole register for last March, and when. An export is
// a read, and a read that leaves the building. So is opening a patient's controlled history.
//
// Both are recorded here, by the handler that serves them rather than by the client reporting
// itself — a view that depends on the screen to say it happened is a view that stops being recorded
// the moment somebody calls the endpoint directly.

public sealed record ControlledAccessRecordDto(
    Guid Id,
    ControlledAccessKind Kind,
    Guid UserId,
    string UserName,
    DateTimeOffset AccessedAt,
    Guid? PharmacyLocationId,
    string? PharmacyLocationName,
    Guid? PatientId,
    string? PatientName,
    DateTimeOffset? FromDate,
    DateTimeOffset? ToDate,
    int RowCount,
    string? Format);

/// <param name="Entries">The patient's controlled events, newest first.</param>
public sealed record PatientControlledHistoryDto(
    Guid PatientId,
    string PatientName,
    string? Mrn,
    IReadOnlyList<PatientControlledEventDto> Entries);

public sealed record PatientControlledEventDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    ControlledRegisterEntryType EntryType,
    string MedicationName,
    decimal Quantity,
    string? PharmacyLocationName,
    string PerformedByName,
    string? WitnessName,
    Guid? PharmacyOrderId,
    string? Notes);

/// <summary>
/// A patient's controlled-drug history (spec §22, §47). Reading it is itself recorded: who opened
/// whose controlled record is the question an investigation starts from.
/// </summary>
public sealed record PatientControlledHistoryQuery(Guid PatientId)
    : IQuery<Result<PatientControlledHistoryDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:controlled:read";
}

public sealed class PatientControlledHistoryQueryHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<PatientControlledHistoryQuery, Result<PatientControlledHistoryDto>>
{
    public async Task<Result<PatientControlledHistoryDto>> Handle(
        PatientControlledHistoryQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<PatientControlledHistoryDto>(
                Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));
        }

        var patient = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == request.PatientId)
            .Select(p => new { p.Name.FirstName, p.Name.LastName, p.Mrn })
            .FirstOrDefaultAsync(cancellationToken);

        if (patient is null)
            return Result.Failure<PatientControlledHistoryDto>(Error.NotFound("Patient.NotFound", "The patient does not exist."));

        var rows = await dbContext.ControlledDrugRegisterEntries.AsNoTracking()
            .Where(e => e.PatientId == request.PatientId)
            .Select(e => new PatientControlledEventDto(
                e.Id,
                e.OccurredAt,
                e.EntryType,
                dbContext.MedicationConcepts.Where(c => c.Id == e.MedicationConceptId).Select(c => c.GenericNameEn).FirstOrDefault() ?? string.Empty,
                e.Quantity,
                dbContext.PharmacyLocations.Where(l => l.Id == e.PharmacyLocationId).Select(l => l.NameEn).FirstOrDefault(),
                dbContext.AppUsers.Where(u => u.Id == e.PerformedByUserId).Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault() ?? string.Empty,
                dbContext.AppUsers.Where(u => u.Id == e.WitnessUserId).Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                e.PharmacyOrderId,
                e.Notes))
            .ToListAsync(cancellationToken);

        // Materialised before ordering: SQLite cannot ORDER BY a DateTimeOffset.
        var entries = rows.OrderByDescending(e => e.OccurredAt).ToList();

        dbContext.ControlledAccessRecords.Add(ControlledAccessRecord.Record(
            ControlledAccessKind.PatientHistoryView,
            userId,
            clock.UtcNow,
            patientId: request.PatientId,
            rowCount: entries.Count));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new PatientControlledHistoryDto(
            request.PatientId, $"{patient.FirstName} {patient.LastName}", patient.Mrn, entries));
    }
}

/// <param name="Rows">The register entries in the window, oldest first, ready to be written to a file.</param>
public sealed record ControlledRegisterExportDto(
    Guid PharmacyLocationId,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    string Format,
    int RowCount,
    IReadOnlyList<ControlledRegisterExportRowDto> Rows);

public sealed record ControlledRegisterExportRowDto(
    DateTimeOffset OccurredAt,
    string MedicationName,
    string? ProductName,
    string? LotNumber,
    ControlledRegisterEntryType EntryType,
    decimal Quantity,
    string PerformedByName,
    string? WitnessName,
    string? PatientName,
    string? ReasonName,
    string? Notes);

/// <summary>
/// Exports the register for a window (spec §22, §47). A command rather than a query because it is a
/// recorded event in its own right: the audit row is written in the same unit of work as the read,
/// so an export that reached somebody's laptop and an export that was never recorded cannot be the
/// same thing.
/// </summary>
public sealed record ExportControlledRegisterCommand(
    Guid PharmacyLocationId,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    Guid? MedicationProductId = null,
    string Format = "CSV") : ICommand<Result<ControlledRegisterExportDto>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:controlled:export";

    public string EntityName => "ControlledDrugRegisterEntry";

    public string? EntityId => PharmacyLocationId.ToString();

    public string? Summary =>
        $"Controlled register exported as {Format} for location {PharmacyLocationId}, "
        + $"{PeriodStart:yyyy-MM-dd} to {PeriodEnd:yyyy-MM-dd}"
        + (MedicationProductId is null ? ", all products" : $", product {MedicationProductId}");
}

public sealed class ExportControlledRegisterCommandValidator : AbstractValidator<ExportControlledRegisterCommand>
{
    public ExportControlledRegisterCommandValidator()
    {
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.Format).NotEmpty().MaximumLength(16);
        RuleFor(x => x.PeriodEnd).GreaterThan(x => x.PeriodStart)
            .WithMessage("The period must end after it starts.");
    }
}

public sealed class ExportControlledRegisterCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<ExportControlledRegisterCommand, Result<ControlledRegisterExportDto>>
{
    public async Task<Result<ControlledRegisterExportDto>> Handle(
        ExportControlledRegisterCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<ControlledRegisterExportDto>(
                Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));
        }

        var rows = await dbContext.ControlledDrugRegisterEntries.AsNoTracking()
            .Where(e => e.PharmacyLocationId == request.PharmacyLocationId)
            .Where(e => request.MedicationProductId == null || e.MedicationProductId == request.MedicationProductId)
            .Select(e => new
            {
                e.OccurredAt,
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == e.MedicationConceptId).Select(c => c.GenericNameEn).FirstOrDefault(),
                ProductName = dbContext.MedicationProducts.Where(p => p.Id == e.MedicationProductId).Select(p => p.BrandNameEn).FirstOrDefault(),
                LotNumber = dbContext.StockLots.Where(l => l.Id == e.StockLotId).Select(l => l.LotNumber).FirstOrDefault(),
                e.EntryType,
                e.Quantity,
                PerformedBy = dbContext.AppUsers.Where(u => u.Id == e.PerformedByUserId).Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                Witness = dbContext.AppUsers.Where(u => u.Id == e.WitnessUserId).Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                PatientName = dbContext.Patients.Where(p => p.Id == e.PatientId).Select(p => p.Name.FirstName + " " + p.Name.LastName).FirstOrDefault(),
                ReasonName = dbContext.ClinicalCatalogItems.Where(i => i.Id == e.ReasonItemId).Select(i => i.NameEn).FirstOrDefault(),
                e.Notes,
            })
            .ToListAsync(cancellationToken);

        var exported = rows
            .Where(r => r.OccurredAt >= request.PeriodStart && r.OccurredAt <= request.PeriodEnd)
            .OrderBy(r => r.OccurredAt)
            .Select(r => new ControlledRegisterExportRowDto(
                r.OccurredAt, r.MedicationName ?? string.Empty, r.ProductName, r.LotNumber, r.EntryType,
                r.Quantity, r.PerformedBy ?? string.Empty, r.Witness, r.PatientName, r.ReasonName, r.Notes))
            .ToList();

        dbContext.ControlledAccessRecords.Add(ControlledAccessRecord.Record(
            ControlledAccessKind.RegisterExport,
            userId,
            clock.UtcNow,
            pharmacyLocationId: request.PharmacyLocationId,
            fromDate: request.PeriodStart,
            toDate: request.PeriodEnd,
            rowCount: exported.Count,
            format: request.Format));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new ControlledRegisterExportDto(
            request.PharmacyLocationId, request.PeriodStart, request.PeriodEnd, request.Format, exported.Count, exported));
    }
}

/// <summary>Who exported what, and who read whose controlled history (spec §22, §47).</summary>
public sealed record ControlledAccessLogQuery(
    ControlledAccessKind? Kind = null,
    Guid? PatientId = null,
    Guid? UserId = null,
    int Take = 200) : IQuery<Result<IReadOnlyList<ControlledAccessRecordDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:controlled:read";
}

public sealed class ControlledAccessLogQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ControlledAccessLogQuery, Result<IReadOnlyList<ControlledAccessRecordDto>>>
{
    public async Task<Result<IReadOnlyList<ControlledAccessRecordDto>>> Handle(
        ControlledAccessLogQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.ControlledAccessRecords.AsNoTracking()
            .Where(a => request.Kind == null || a.Kind == request.Kind)
            .Where(a => request.PatientId == null || a.PatientId == request.PatientId)
            .Where(a => request.UserId == null || a.UserId == request.UserId)
            .Select(a => new ControlledAccessRecordDto(
                a.Id,
                a.Kind,
                a.UserId,
                dbContext.AppUsers.Where(u => u.Id == a.UserId).Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault() ?? string.Empty,
                a.AccessedAt,
                a.PharmacyLocationId,
                dbContext.PharmacyLocations.Where(l => l.Id == a.PharmacyLocationId).Select(l => l.NameEn).FirstOrDefault(),
                a.PatientId,
                dbContext.Patients.Where(p => p.Id == a.PatientId).Select(p => p.Name.FirstName + " " + p.Name.LastName).FirstOrDefault(),
                a.FromDate,
                a.ToDate,
                a.RowCount,
                a.Format))
            .ToListAsync(cancellationToken);

        // Materialised before ordering: SQLite cannot ORDER BY a DateTimeOffset.
        return Result.Success<IReadOnlyList<ControlledAccessRecordDto>>(
            rows.OrderByDescending(a => a.AccessedAt).Take(Math.Clamp(request.Take, 1, 1000)).ToList());
    }
}
