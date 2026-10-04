using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Patients.Commands.UpdatePatientDemographics;

public sealed class UpdatePatientDemographicsCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdatePatientDemographicsCommand, Result>
{
    public async Task<Result> Handle(UpdatePatientDemographicsCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Patient>();

        var patient = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (patient is null)
            return Result.Failure(Error.NotFound("Patient.NotFound", $"Patient '{request.Id}' was not found."));

        if (!string.IsNullOrWhiteSpace(request.NationalId))
        {
            var nationalIdTaken = await dbContext.Patients.AsNoTracking()
                .AnyAsync(p => p.NationalId == request.NationalId.Trim() && p.Id != request.Id, cancellationToken);

            if (nationalIdTaken)
                return Result.Failure(Error.Conflict("Patient.NationalIdTaken", $"National ID '{request.NationalId}' is already registered to another patient."));
        }

        patient.UpdateDemographics(
            PersonName.Create(request.FirstName, request.LastName, request.MiddleName),
            request.BiologicalSex,
            request.Gender,
            request.BloodType,
            request.PhoneNumber,
            request.Email,
            request.AddressLine,
            request.City,
            request.NationalId,
            request.DateOfBirth);

        repository.Update(patient);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
