using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.MedicationAdministrations.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicationAdministrations.Queries.GetDueMedicationWorklist;

/// <summary>
/// The nursing medication round (Master EMR Spec §34): every still-scheduled dose that is already
/// late or falls due within the lookahead window, ordered so the most overdue leads. Bed location
/// comes from the patient's active admission where there is one.
///
/// The due/overdue split is computed in memory because DateTimeOffset range comparisons do not
/// translate on the SQLite test provider.
/// </summary>
public sealed class GetDueMedicationWorklistQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetDueMedicationWorklistQuery, Result<IReadOnlyList<DueMedicationWorklistItemDto>>>
{
    public async Task<Result<IReadOnlyList<DueMedicationWorklistItemDto>>> Handle(
        GetDueMedicationWorklistQuery request, CancellationToken cancellationToken)
    {
        var scheduled = await dbContext.MedicationAdministrations.AsNoTracking()
            .Where(administration => administration.Status == MedicationAdministrationStatus.Scheduled)
            .Join(
                dbContext.Patients.AsNoTracking(),
                administration => administration.PatientId,
                patient => patient.Id,
                (administration, patient) => new
                {
                    administration.Id,
                    PatientId = patient.Id,
                    patient.Name.FirstName,
                    patient.Name.LastName,
                    patient.Mrn,
                    administration.MedicationName,
                    administration.Dose,
                    administration.Route,
                    administration.ScheduledAt,
                })
            .ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var cutoff = now.AddMinutes(request.LookaheadMinutes);
        var dueNow = scheduled.Where(administration => administration.ScheduledAt <= cutoff).ToList();

        if (dueNow.Count == 0)
            return Result.Success<IReadOnlyList<DueMedicationWorklistItemDto>>([]);

        var patientIds = dueNow.Select(administration => administration.PatientId).Distinct().ToList();

        var locations = await (
            from admission in dbContext.Admissions.AsNoTracking()
            where patientIds.Contains(admission.PatientId) && admission.Status == AdmissionStatus.Active
            join ward in dbContext.Wards.AsNoTracking() on admission.WardId equals ward.Id
            join room in dbContext.Rooms.AsNoTracking() on admission.RoomId equals room.Id
            join bed in dbContext.Beds.AsNoTracking() on admission.BedId equals bed.Id
            select new { admission.PatientId, WardName = ward.NameEn, RoomCode = room.Code, BedCode = bed.Code })
            .ToListAsync(cancellationToken);

        var locationByPatient = locations
            .GroupBy(location => location.PatientId)
            .ToDictionary(group => group.Key, group => group.First());

        var items = dueNow
            .Select(administration =>
            {
                locationByPatient.TryGetValue(administration.PatientId, out var location);

                return new DueMedicationWorklistItemDto(
                    administration.Id,
                    administration.PatientId,
                    administration.FirstName,
                    administration.LastName,
                    administration.Mrn,
                    administration.MedicationName,
                    administration.Dose,
                    administration.Route,
                    administration.ScheduledAt,
                    administration.ScheduledAt < now,
                    location?.WardName,
                    location?.RoomCode,
                    location?.BedCode);
            })
            .OrderBy(item => item.ScheduledAt)
            .ToList();

        return Result.Success<IReadOnlyList<DueMedicationWorklistItemDto>>(items);
    }
}
