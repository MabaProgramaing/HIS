using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Surgery.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Surgery.Queries;

public sealed record ListSurgeryCasesForPatientQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<SurgeryCaseDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:surgery:read";
}

public sealed record GetSurgeryCaseByIdQuery(Guid Id) : IQuery<Result<SurgeryCaseDto>>, IRequirePermission
{
    public string PermissionCode => "emr:surgery:read";
}

/// <summary>The theatre list (spec §29): cases that have not yet been completed or cancelled.</summary>
public sealed record GetTheatreListQuery : IQuery<Result<IReadOnlyList<TheatreListItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:surgery:read";
}

public sealed record GetAnaesthesiaRecordForCaseQuery(Guid SurgeryCaseId)
    : IQuery<Result<AnaesthesiaRecordDto?>>, IRequirePermission
{
    public string PermissionCode => "emr:anaesthesia:read";
}

public sealed class ListSurgeryCasesForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSurgeryCasesForPatientQuery, Result<IReadOnlyList<SurgeryCaseDto>>>
{
    public async Task<Result<IReadOnlyList<SurgeryCaseDto>>> Handle(
        ListSurgeryCasesForPatientQuery request, CancellationToken cancellationToken)
    {
        var cases = await dbContext.SurgeryCases.AsNoTracking()
            .Where(c => c.PatientId == request.PatientId)
            .ToListAsync(cancellationToken);

        var surgeonNames = await SurgeryProjection.ResolveSurgeonNamesAsync(
            dbContext, cases.Select(c => c.PrimarySurgeonId), cancellationToken);

        // Ordered in memory: DateTimeOffset ORDER BY is not translatable on the SQLite test provider.
        var dtos = cases
            .OrderByDescending(c => c.ScheduledFor)
            .Select(c => SurgeryProjection.ToDto(c, surgeonNames.GetValueOrDefault(c.PrimarySurgeonId)))
            .ToList();

        return Result.Success<IReadOnlyList<SurgeryCaseDto>>(dtos);
    }
}

public sealed class GetSurgeryCaseByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetSurgeryCaseByIdQuery, Result<SurgeryCaseDto>>
{
    public async Task<Result<SurgeryCaseDto>> Handle(GetSurgeryCaseByIdQuery request, CancellationToken cancellationToken)
    {
        var surgeryCase = await dbContext.SurgeryCases.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (surgeryCase is null)
            return Result.Failure<SurgeryCaseDto>(Error.NotFound("SurgeryCase.NotFound", $"Surgery case '{request.Id}' was not found."));

        var surgeonNames = await SurgeryProjection.ResolveSurgeonNamesAsync(
            dbContext, [surgeryCase.PrimarySurgeonId], cancellationToken);

        return Result.Success(SurgeryProjection.ToDto(surgeryCase, surgeonNames.GetValueOrDefault(surgeryCase.PrimarySurgeonId)));
    }
}

public sealed class GetTheatreListQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetTheatreListQuery, Result<IReadOnlyList<TheatreListItemDto>>>
{
    public async Task<Result<IReadOnlyList<TheatreListItemDto>>> Handle(
        GetTheatreListQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.SurgeryCases.AsNoTracking()
            .Where(c => c.Status != SurgeryCaseStatus.Completed && c.Status != SurgeryCaseStatus.Cancelled)
            .Join(
                dbContext.Patients.AsNoTracking(),
                surgeryCase => surgeryCase.PatientId,
                patient => patient.Id,
                (surgeryCase, patient) => new TheatreListItemDto(
                    surgeryCase.Id,
                    patient.Id,
                    patient.Name.FirstName,
                    patient.Name.LastName,
                    patient.Mrn,
                    surgeryCase.PlannedProcedureName,
                    surgeryCase.Laterality.ToString(),
                    surgeryCase.AnatomicalSite,
                    surgeryCase.ScheduledFor,
                    surgeryCase.TheatreLocation,
                    surgeryCase.Status.ToString(),
                    surgeryCase.PrimarySurgeonId,
                    null,
                    surgeryCase.ConsentId != null,
                    surgeryCase.SafetyChecklistCompleted))
            .ToListAsync(cancellationToken);

        var surgeonNames = await SurgeryProjection.ResolveSurgeonNamesAsync(
            dbContext, rows.Select(r => r.PrimarySurgeonId), cancellationToken);

        var items = rows
            .Select(r => r with { PrimarySurgeonName = surgeonNames.GetValueOrDefault(r.PrimarySurgeonId) })
            .OrderBy(r => r.ScheduledFor)
            .ToList();

        return Result.Success<IReadOnlyList<TheatreListItemDto>>(items);
    }
}

public sealed class GetAnaesthesiaRecordForCaseQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetAnaesthesiaRecordForCaseQuery, Result<AnaesthesiaRecordDto?>>
{
    public async Task<Result<AnaesthesiaRecordDto?>> Handle(
        GetAnaesthesiaRecordForCaseQuery request, CancellationToken cancellationToken)
    {
        var record = await dbContext.AnaesthesiaRecords.AsNoTracking()
            .FirstOrDefaultAsync(r => r.SurgeryCaseId == request.SurgeryCaseId, cancellationToken);

        if (record is null)
            return Result.Success<AnaesthesiaRecordDto?>(null);

        var events = await dbContext.AnaesthesiaEvents.AsNoTracking()
            .Where(e => e.AnaesthesiaRecordId == record.Id)
            .Select(e => new AnaesthesiaEventDto(
                e.Id,
                e.EventType.ToString(),
                e.OccurredAt,
                e.Description,
                e.MedicationDefinitionId,
                e.Dose,
                e.Route,
                e.DoseValue,
                e.DoseUnitItemId,
                e.RouteItemId,
                e.HeartRate,
                e.SystolicBloodPressure,
                e.DiastolicBloodPressure,
                e.OxygenSaturation))
            .ToListAsync(cancellationToken);

        var anaesthetistName = await dbContext.AppUsers.AsNoTracking()
            .Where(u => u.Id == record.AnaesthetistId)
            .Select(u => u.Name.FirstName + " " + u.Name.LastName)
            .FirstOrDefaultAsync(cancellationToken);

        return Result.Success<AnaesthesiaRecordDto?>(new AnaesthesiaRecordDto(
            record.Id,
            record.SurgeryCaseId,
            record.PatientId,
            record.AnaesthetistId,
            anaesthetistName,
            record.AnaesthesiaType.ToString(),
            record.Status.ToString(),
            record.AsaClassificationItemId,
            record.AsaClassification,
            record.AirwayAssessmentItemId,
            record.AirwayAssessment,
            record.RelevantHistory,
            record.FastingStatus,
            record.AnaesthesiaPlan,
            record.IdentifiedRisks,
            record.StartedAt,
            record.EndedAt,
            record.MonitoringUsed,
            record.RecoveryNotes,
            record.AldreteScore,
            record.PostAnaestheticInstructions,
            events.OrderBy(e => e.OccurredAt).ToList()));
    }
}

internal static class SurgeryProjection
{
    public static async Task<Dictionary<Guid, string>> ResolveSurgeonNamesAsync(
        IApplicationDbContext dbContext, IEnumerable<Guid> surgeonIds, CancellationToken cancellationToken)
    {
        var ids = surgeonIds.Distinct().ToList();

        if (ids.Count == 0)
            return [];

        return await dbContext.AppUsers.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => $"{u.Name.FirstName} {u.Name.LastName}".Trim(), cancellationToken);
    }

    public static SurgeryCaseDto ToDto(SurgeryCase c, string? primarySurgeonName) =>
        new(
            c.Id,
            c.PatientId,
            c.EncounterId,
            c.AdmissionId,
            c.PlannedProcedureDefinitionId,
            c.PlannedProcedureName,
            c.PreOperativeDiagnosisId,
            c.PreOperativeDiagnosisText,
            c.PrimarySurgeonId,
            primarySurgeonName,
            c.Assistants,
            c.Laterality.ToString(),
            c.AnatomicalSiteItemId,
            c.AnatomicalSite,
            c.ScheduledFor,
            c.TheatreLocation,
            c.Status.ToString(),
            c.ConsentId,
            c.SafetyChecklistCompleted,
            c.PreOperativeAssessment,
            c.AsaClassificationItemId,
            c.AsaClassification,
            c.PreOperativeRisks,
            c.StartedAt,
            c.EndedAt,
            c.PerformedProcedureDefinitionId,
            c.PerformedProcedureName,
            c.OperativeFindings,
            c.ImplantsUsed,
            c.MaterialsUsed,
            c.EstimatedBloodLoss,
            c.EstimatedBloodLossMl,
            c.IntraOperativeComplications,
            c.PostOperativeDiagnosisId,
            c.PostOperativeDiagnosisText,
            c.RecoveryNotes,
            c.PostOperativeInstructions,
            c.Outcome?.ToString(),
            c.OperativeReport,
            c.ReportSignedAt,
            c.CancellationReason);
}
