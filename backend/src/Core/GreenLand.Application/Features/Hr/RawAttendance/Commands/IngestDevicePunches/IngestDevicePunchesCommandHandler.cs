using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Attendance;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.RawAttendance.Commands.IngestDevicePunches;

public sealed class IngestDevicePunchesCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<IngestDevicePunchesCommand, Result>
{
    public async Task<Result> Handle(IngestDevicePunchesCommand request, CancellationToken cancellationToken)
    {
        var device = await unitOfWork.Repository<BiometricDevice>().GetByIdAsync(request.DeviceId, cancellationToken);

        if (device is null)
            return Result.Failure(Error.NotFound("BiometricDevice.NotFound", $"Device '{request.DeviceId}' was not found."));

        if (!device.IsActive)
            return Result.Failure(Error.Validation("BiometricDevice.Inactive", "An inactive device cannot report punches."));

        // HIS-192: the batch id is the caller's idempotency key, and until now it was accepted, stored and
        // indexed but never read back -- a promise the system did not keep. The realistic replay is not a
        // single stray punch but a vendor adapter re-POSTing a batch whose response it never saw, so the
        // whole batch arrives a second time under the same id. Refusing it here is what makes that retry a
        // no-op instead of a second copy of every punch in it.
        //
        // Checked across all devices rather than per device: a Guid is globally unique by construction, so
        // the same id arriving from a second device is the same retry routed differently, or a caller bug.
        // Either way the batch has already been recorded and recording it again records nothing new.
        //
        // A null batch id claims no idempotency and is left alone -- the manual and single-punch paths pass
        // null, and refusing them would be refusing a claim nobody made.
        if (request.ImportBatchId is { } importBatchId)
        {
            var batchAlreadyIngested = await dbContext.RawAttendanceTransactions.AsNoTracking()
                .AnyAsync(t => t.ImportBatchId == importBatchId, cancellationToken);

            if (batchAlreadyIngested)
                return Result.Failure(Error.Conflict(
                    "RawAttendanceTransaction.DuplicateImportBatch",
                    $"Import batch '{importBatchId}' has already been ingested. Use a new batch id for punches that have not been recorded yet."));
        }

        var employeeIds = request.Punches.Select(p => p.EmployeeId).Distinct().ToList();
        var existingEmployeeIds = await dbContext.Employees.AsNoTracking()
            .Where(e => employeeIds.Contains(e.Id))
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        var missingEmployeeIds = employeeIds.Except(existingEmployeeIds).ToList();

        if (missingEmployeeIds.Count > 0)
            return Result.Failure(Error.Validation(
                "RawAttendanceTransaction.InvalidEmployee", $"The following employees do not exist: {string.Join(", ", missingEmployeeIds)}."));

        var source = MapSource(device.Type);
        var now = dateTimeProvider.UtcNow;
        var transactionRepository = unitOfWork.Repository<RawAttendanceTransaction>();

        // A representative transaction id per affected (employee, attendance date) pair -- resolved here
        // (a pure read against employee/shift data, safe before the transactions themselves are saved) so
        // the recalculation loop below can name which punch triggered a skip, if one occurs.
        var representativeTransactionByPair = new Dictionary<(Guid EmployeeId, DateOnly Date), Guid>();

        foreach (var punch in request.Punches)
        {
            var transaction = RawAttendanceTransaction.Create(
                device.Id, punch.EmployeeId, punch.PunchTimestamp.ToUniversalTime(), punch.PunchType, source, punch.Location, punch.RawData, request.ImportBatchId, now);

            await transactionRepository.AddAsync(transaction, cancellationToken);

            var attendanceDate = await AttendanceRecalculationRunner.ResolveAttendanceDateAsync(
                unitOfWork, punch.EmployeeId, punch.PunchTimestamp.ToUniversalTime(), cancellationToken);

            representativeTransactionByPair[(punch.EmployeeId, attendanceDate)] = transaction.Id;
        }

        device.RecordSync(now);
        unitOfWork.Repository<BiometricDevice>().Update(device);

        // The Attendance Engine reads punches back via a plain LINQ query against the DbContext, which
        // hits the database, not this unit of work's tracked-but-unsaved changes -- so the new punches
        // must be persisted before recalculation runs, or it would never see the punches it was just given.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var skippedRepository = unitOfWork.Repository<SkippedAttendanceRecalculation>();

        foreach (var ((employeeId, date), transactionId) in representativeTransactionByPair)
        {
            // The raw punches are always recorded above (immutable historical facts) -- but a closed
            // attendance period's calculated record must not silently change underneath it. See
            // AttendancePeriodGate's own doc comment. Spec §54 gap-analysis finding: this skip previously
            // left no trace anywhere -- SkippedAttendanceRecalculation is that trace now.
            if (await AttendancePeriodGate.IsClosedAsync(unitOfWork, dbContext, employeeId, date, cancellationToken))
            {
                await skippedRepository.AddAsync(
                    SkippedAttendanceRecalculation.Create(transactionId, employeeId, date, now), cancellationToken);
                continue;
            }

            var recalcResult = await AttendanceRecalculationRunner.RecalculateAsync(unitOfWork, dbContext, employeeId, date, now, cancellationToken);

            if (recalcResult.IsFailure)
                return recalcResult;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    private static AttendanceSource MapSource(BiometricDeviceType deviceType) => deviceType switch
    {
        BiometricDeviceType.Fingerprint => AttendanceSource.Fingerprint,
        BiometricDeviceType.FaceRecognition => AttendanceSource.FaceRecognition,
        BiometricDeviceType.Rfid => AttendanceSource.Rfid,
        BiometricDeviceType.Nfc => AttendanceSource.Nfc,
        BiometricDeviceType.AccessControlTerminal => AttendanceSource.AccessControlTerminal,
        _ => AttendanceSource.Imported
    };
}
