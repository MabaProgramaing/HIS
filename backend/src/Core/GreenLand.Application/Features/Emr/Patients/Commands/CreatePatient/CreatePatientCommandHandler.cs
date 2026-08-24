using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Patients.Commands.CreatePatient;

public sealed class CreatePatientCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreatePatientCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePatientCommand request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.NationalId))
        {
            var nationalIdTaken = await dbContext.Patients.AsNoTracking()
                .AnyAsync(p => p.NationalId == request.NationalId.Trim(), cancellationToken);

            if (nationalIdTaken)
                return Result.Failure<Guid>(Error.Conflict("Patient.NationalIdTaken", $"National ID '{request.NationalId}' is already registered to another patient."));
        }

        var patient = Patient.Create(
            PersonName.Create(request.FirstName, request.LastName, request.MiddleName),
            request.DateOfBirth,
            request.BiologicalSex,
            request.Gender,
            request.BloodType,
            request.PhoneNumber,
            request.Email,
            request.AddressLine,
            request.City,
            request.NationalId,
            request.ConfidentialityLevel);

        var repository = unitOfWork.Repository<Patient>();
        await repository.AddAsync(patient, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(patient.Id);
    }
}
