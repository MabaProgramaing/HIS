using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Patients.Commands.UpdatePatientExtendedDemographics;

public sealed class UpdatePatientExtendedDemographicsCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdatePatientExtendedDemographicsCommand, Result>
{
    public async Task<Result> Handle(UpdatePatientExtendedDemographicsCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Patient>();
        var patient = await repository.GetByIdAsync(request.PatientId, cancellationToken);

        if (patient is null)
            return Result.Failure(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        // Coded demographics (policy §16): every submitted item resolves its text snapshot.
        var resolutions = new (Guid? ItemId, string Catalog)[]
        {
            (request.MaritalStatusItemId, "marital-status"),
            (request.NationalityItemId, "nationality"),
            (request.PreferredLanguageItemId, "language"),
            (request.OccupationItemId, "occupation"),
            (request.CityItemId, "city"),
            (request.EmergencyContactRelationItemId, "relationship"),
            (request.GuardianRelationItemId, "relationship"),
        };

        var names = new string?[resolutions.Length];

        for (var i = 0; i < resolutions.Length; i++)
        {
            if (resolutions[i].ItemId is not { } itemId)
                continue;

            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, itemId, resolutions[i].Catalog, cancellationToken);

            if (resolved.IsFailure)
                return Result.Failure(resolved.FirstError);

            names[i] = resolved.Value;
        }

        patient.UpdateExtendedDemographics(
            request.PassportNumber,
            request.ExternalIdentifiers,
            request.ArabicName,
            request.MaritalStatusItemId, names[0],
            request.NationalityItemId, names[1],
            request.PreferredLanguageItemId, names[2],
            request.OccupationItemId, names[3],
            request.CityItemId,
            request.SecondaryPhoneNumber,
            request.Country);

        patient.SetEmergencyContact(
            request.EmergencyContactName,
            request.EmergencyContactRelationItemId,
            names[5] ?? request.EmergencyContactRelation,
            request.EmergencyContactPhone);

        patient.SetGuardian(
            request.GuardianName,
            request.GuardianRelationItemId,
            names[6] ?? request.GuardianRelation,
            request.GuardianPhone,
            request.GuardianAuthorizationInfo);

        repository.Update(patient);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
