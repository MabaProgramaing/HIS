using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Surgery.Commands;

public sealed class BookSurgeryCaseCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<BookSurgeryCaseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(BookSurgeryCaseCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        var surgeonExists = await dbContext.AppUsers.AsNoTracking()
            .AnyAsync(u => u.Id == request.PrimarySurgeonId && u.IsActive, cancellationToken);

        if (!surgeonExists)
            return Result.Failure<Guid>(Error.Validation("SurgeryCase.InvalidSurgeon", "The primary surgeon is not an active user."));

        // Structured planned procedure (policy §12): the definition resolves the name snapshot.
        var procedureName = request.PlannedProcedureName;

        if (request.PlannedProcedureDefinitionId is { } procedureId)
        {
            var name = await dbContext.ProcedureDefinitions.AsNoTracking()
                .Where(d => d.Id == procedureId && d.IsActive).Select(d => d.NameEn)
                .FirstOrDefaultAsync(cancellationToken);

            if (name is null)
                return Result.Failure<Guid>(Error.Validation("SurgeryCase.InvalidProcedure", "The selected procedure is not an active catalog entry."));

            procedureName = name;
        }

        if (string.IsNullOrWhiteSpace(procedureName))
            return Result.Failure<Guid>(Error.Validation(
                "SurgeryCase.ProcedureRequired", "Select the planned procedure from the catalog, or give it a name."));

        var diagnosisText = request.PreOperativeDiagnosisText;

        if (request.PreOperativeDiagnosisId is { } diagnosisId)
        {
            var name = await dbContext.DiagnosisDefinitions.AsNoTracking()
                .Where(d => d.Id == diagnosisId && d.IsActive).Select(d => d.NameEn)
                .FirstOrDefaultAsync(cancellationToken);

            if (name is null)
                return Result.Failure<Guid>(Error.Validation("SurgeryCase.InvalidDiagnosis", "The selected diagnosis is not an active catalog entry."));

            diagnosisText = name;
        }

        var surgeryCase = SurgeryCase.Book(
            request.PatientId, procedureName, request.PrimarySurgeonId, request.ScheduledFor, request.Laterality,
            request.EncounterId, request.AdmissionId, request.PlannedProcedureDefinitionId,
            request.PreOperativeDiagnosisId, diagnosisText, request.AnatomicalSiteItemId, request.AnatomicalSite,
            request.Assistants, request.TheatreLocation);

        await unitOfWork.Repository<SurgeryCase>().AddAsync(surgeryCase, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(surgeryCase.Id);
    }
}

public sealed class RecordPreOperativeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RecordPreOperativeCommand, Result>
{
    public async Task<Result> Handle(RecordPreOperativeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SurgeryCase>();
        var surgeryCase = await repository.GetByIdAsync(request.SurgeryCaseId, cancellationToken);

        if (surgeryCase is null)
            return Result.Failure(Error.NotFound("SurgeryCase.NotFound", $"Surgery case '{request.SurgeryCaseId}' was not found."));

        if (request.ConsentId is { } consentId)
        {
            var consentIsValid = await dbContext.PatientConsents.AsNoTracking()
                .AnyAsync(c => c.Id == consentId && c.PatientId == surgeryCase.PatientId && c.Status == ConsentStatus.Active, cancellationToken);

            if (!consentIsValid)
                return Result.Failure(Error.Validation(
                    "SurgeryCase.InvalidConsent", "That consent does not belong to this patient or is no longer active."));
        }

        try
        {
            surgeryCase.RecordPreOperative(
                request.ConsentId, request.SafetyChecklistCompleted, request.PreOperativeAssessment,
                request.AsaClassificationItemId, request.AsaClassification, request.PreOperativeRisks);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("SurgeryCase.InvalidStatus", ex.Message));
        }

        repository.Update(surgeryCase);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class StartSurgeryCaseCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<StartSurgeryCaseCommand, Result>
{
    public async Task<Result> Handle(StartSurgeryCaseCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SurgeryCase>();
        var surgeryCase = await repository.GetByIdAsync(request.SurgeryCaseId, cancellationToken);

        if (surgeryCase is null)
            return Result.Failure(Error.NotFound("SurgeryCase.NotFound", $"Surgery case '{request.SurgeryCaseId}' was not found."));

        try
        {
            surgeryCase.Start(dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("SurgeryCase.NotReady", ex.Message));
        }

        repository.Update(surgeryCase);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class RecordIntraOperativeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RecordIntraOperativeCommand, Result>
{
    public async Task<Result> Handle(RecordIntraOperativeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SurgeryCase>();
        var surgeryCase = await repository.GetByIdAsync(request.SurgeryCaseId, cancellationToken);

        if (surgeryCase is null)
            return Result.Failure(Error.NotFound("SurgeryCase.NotFound", $"Surgery case '{request.SurgeryCaseId}' was not found."));

        var procedureName = request.PerformedProcedureName;

        if (request.PerformedProcedureDefinitionId is { } procedureId)
        {
            var name = await dbContext.ProcedureDefinitions.AsNoTracking()
                .Where(d => d.Id == procedureId && d.IsActive).Select(d => d.NameEn)
                .FirstOrDefaultAsync(cancellationToken);

            if (name is null)
                return Result.Failure(Error.Validation("SurgeryCase.InvalidProcedure", "The selected procedure is not an active catalog entry."));

            procedureName = name;
        }

        try
        {
            surgeryCase.RecordIntraOperative(
                request.PerformedProcedureDefinitionId, procedureName, request.OperativeFindings,
                request.ImplantsUsed, request.MaterialsUsed, request.EstimatedBloodLoss, request.IntraOperativeComplications,
                request.EstimatedBloodLossMl);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("SurgeryCase.InvalidStatus", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("SurgeryCase.InvalidRequest", ex.Message));
        }

        repository.Update(surgeryCase);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class MoveSurgeryCaseToRecoveryCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MoveSurgeryCaseToRecoveryCommand, Result>
{
    public async Task<Result> Handle(MoveSurgeryCaseToRecoveryCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SurgeryCase>();
        var surgeryCase = await repository.GetByIdAsync(request.SurgeryCaseId, cancellationToken);

        if (surgeryCase is null)
            return Result.Failure(Error.NotFound("SurgeryCase.NotFound", $"Surgery case '{request.SurgeryCaseId}' was not found."));

        try
        {
            surgeryCase.MoveToRecovery(dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("SurgeryCase.InvalidStatus", ex.Message));
        }

        repository.Update(surgeryCase);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class RecordPostOperativeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RecordPostOperativeCommand, Result>
{
    public async Task<Result> Handle(RecordPostOperativeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SurgeryCase>();
        var surgeryCase = await repository.GetByIdAsync(request.SurgeryCaseId, cancellationToken);

        if (surgeryCase is null)
            return Result.Failure(Error.NotFound("SurgeryCase.NotFound", $"Surgery case '{request.SurgeryCaseId}' was not found."));

        var diagnosisText = request.PostOperativeDiagnosisText;

        if (request.PostOperativeDiagnosisId is { } diagnosisId)
        {
            var name = await dbContext.DiagnosisDefinitions.AsNoTracking()
                .Where(d => d.Id == diagnosisId && d.IsActive).Select(d => d.NameEn)
                .FirstOrDefaultAsync(cancellationToken);

            if (name is null)
                return Result.Failure(Error.Validation("SurgeryCase.InvalidDiagnosis", "The selected diagnosis is not an active catalog entry."));

            diagnosisText = name;
        }

        try
        {
            surgeryCase.RecordPostOperative(
                request.PostOperativeDiagnosisId, diagnosisText, request.RecoveryNotes,
                request.PostOperativeInstructions, request.Outcome, request.OperativeReport);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("SurgeryCase.InvalidStatus", ex.Message));
        }

        repository.Update(surgeryCase);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class SignOperativeReportCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SignOperativeReportCommand, Result>
{
    public async Task<Result> Handle(SignOperativeReportCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<SurgeryCase>();
        var surgeryCase = await repository.GetByIdAsync(request.SurgeryCaseId, cancellationToken);

        if (surgeryCase is null)
            return Result.Failure(Error.NotFound("SurgeryCase.NotFound", $"Surgery case '{request.SurgeryCaseId}' was not found."));

        try
        {
            surgeryCase.SignOperativeReport(currentUser.UserId.Value, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("SurgeryCase.CannotSign", ex.Message));
        }

        repository.Update(surgeryCase);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class CancelSurgeryCaseCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CancelSurgeryCaseCommand, Result>
{
    public async Task<Result> Handle(CancelSurgeryCaseCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SurgeryCase>();
        var surgeryCase = await repository.GetByIdAsync(request.SurgeryCaseId, cancellationToken);

        if (surgeryCase is null)
            return Result.Failure(Error.NotFound("SurgeryCase.NotFound", $"Surgery case '{request.SurgeryCaseId}' was not found."));

        try
        {
            surgeryCase.Cancel(request.Reason);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("SurgeryCase.CannotCancel", ex.Message));
        }

        repository.Update(surgeryCase);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// --- Anaesthesia -----------------------------------------------------------

public sealed class StartAnaesthesiaAssessmentCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<StartAnaesthesiaAssessmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(StartAnaesthesiaAssessmentCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var surgeryCase = await dbContext.SurgeryCases.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.SurgeryCaseId, cancellationToken);

        if (surgeryCase is null)
            return Result.Failure<Guid>(Error.NotFound("SurgeryCase.NotFound", $"Surgery case '{request.SurgeryCaseId}' was not found."));

        var alreadyExists = await dbContext.AnaesthesiaRecords.AsNoTracking()
            .AnyAsync(r => r.SurgeryCaseId == request.SurgeryCaseId, cancellationToken);

        if (alreadyExists)
            return Result.Failure<Guid>(Error.Conflict(
                "AnaesthesiaRecord.AlreadyExists", "This case already has an anaesthesia record."));

        var record = AnaesthesiaRecord.StartAssessment(
            request.SurgeryCaseId, surgeryCase.PatientId, currentUser.UserId.Value, request.AnaesthesiaType,
            request.AsaClassificationItemId, request.AsaClassification, request.AirwayAssessmentItemId,
            request.AirwayAssessment, request.RelevantHistory, request.FastingStatus, request.AnaesthesiaPlan,
            request.IdentifiedRisks);

        await unitOfWork.Repository<AnaesthesiaRecord>().AddAsync(record, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(record.Id);
    }
}

public sealed class UpdateAnaesthesiaAssessmentCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateAnaesthesiaAssessmentCommand, Result>
{
    public async Task<Result> Handle(UpdateAnaesthesiaAssessmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AnaesthesiaRecord>();
        var record = await repository.GetByIdAsync(request.AnaesthesiaRecordId, cancellationToken);

        if (record is null)
            return Result.Failure(Error.NotFound("AnaesthesiaRecord.NotFound", "That anaesthesia record was not found."));

        try
        {
            record.UpdateAssessment(
                request.AnaesthesiaType, request.AsaClassificationItemId, request.AsaClassification,
                request.AirwayAssessmentItemId, request.AirwayAssessment, request.RelevantHistory,
                request.FastingStatus, request.AnaesthesiaPlan, request.IdentifiedRisks);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("AnaesthesiaRecord.InvalidStatus", ex.Message));
        }

        repository.Update(record);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class BeginAnaesthesiaCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<BeginAnaesthesiaCommand, Result>
{
    public async Task<Result> Handle(BeginAnaesthesiaCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AnaesthesiaRecord>();
        var record = await repository.GetByIdAsync(request.AnaesthesiaRecordId, cancellationToken);

        if (record is null)
            return Result.Failure(Error.NotFound("AnaesthesiaRecord.NotFound", "That anaesthesia record was not found."));

        try
        {
            record.Begin(dateTimeProvider.UtcNow, request.MonitoringUsed);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("AnaesthesiaRecord.InvalidStatus", ex.Message));
        }

        repository.Update(record);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class LogAnaesthesiaEventCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<LogAnaesthesiaEventCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(LogAnaesthesiaEventCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AnaesthesiaRecord>();
        var record = await repository.GetByIdAsync(request.AnaesthesiaRecordId, cancellationToken);

        if (record is null)
            return Result.Failure<Guid>(Error.NotFound("AnaesthesiaRecord.NotFound", "That anaesthesia record was not found."));

        try
        {
            record.EnsureEventsCanBeLogged();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("AnaesthesiaRecord.InvalidStatus", ex.Message));
        }

        if (request.MedicationDefinitionId is { } medicationId)
        {
            var medicationExists = await dbContext.MedicationDefinitions.AsNoTracking()
                .AnyAsync(d => d.Id == medicationId && d.IsActive, cancellationToken);

            if (!medicationExists)
                return Result.Failure<Guid>(Error.Validation(
                    "AnaesthesiaEvent.InvalidMedication", "The selected medication is not an active catalog entry."));
        }

        // Coded dose and route (structured-data policy §16); the text columns keep the snapshot.
        var dose = request.Dose;
        if (request.DoseValue is { } doseValue && request.DoseUnitItemId is { } doseUnitItemId)
        {
            var unit = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, doseUnitItemId, "dose-unit", cancellationToken);
            if (unit.IsFailure)
                return Result.Failure<Guid>(unit.FirstError);
            dose = $"{doseValue.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)} {unit.Value}";
        }

        var route = request.Route;
        if (request.RouteItemId is { } routeItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, routeItemId, "route", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            route = resolved.Value;
        }

        var anaesthesiaEvent = AnaesthesiaEvent.Create(
            request.AnaesthesiaRecordId, request.EventType, request.OccurredAt, request.Description,
            request.MedicationDefinitionId, dose, route, request.HeartRate,
            request.SystolicBloodPressure, request.DiastolicBloodPressure, request.OxygenSaturation,
            request.DoseValue, request.DoseUnitItemId, request.RouteItemId);

        await unitOfWork.Repository<AnaesthesiaEvent>().AddAsync(anaesthesiaEvent, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(anaesthesiaEvent.Id);
    }
}

public sealed class CompleteAnaesthesiaCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompleteAnaesthesiaCommand, Result>
{
    public async Task<Result> Handle(CompleteAnaesthesiaCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AnaesthesiaRecord>();
        var record = await repository.GetByIdAsync(request.AnaesthesiaRecordId, cancellationToken);

        if (record is null)
            return Result.Failure(Error.NotFound("AnaesthesiaRecord.NotFound", "That anaesthesia record was not found."));

        try
        {
            record.Complete(
                dateTimeProvider.UtcNow, request.RecoveryNotes, request.AldreteScore, request.PostAnaestheticInstructions);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("AnaesthesiaRecord.InvalidStatus", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("AnaesthesiaRecord.InvalidValue", ex.Message));
        }

        repository.Update(record);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
