using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Patients.Queries.GetPatientById;

public sealed class GetPatientByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPatientByIdQuery, Result<PatientDto>>
{
    public async Task<Result<PatientDto>> Handle(GetPatientByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.Patients
            .AsNoTracking()
            .Where(p => p.Id == request.Id)
            .Select(p => new PatientDto(
                p.Id,
                p.Mrn,
                p.Name.FirstName,
                p.Name.LastName,
                p.Name.MiddleName,
                p.DateOfBirth,
                p.BiologicalSex.ToString(),
                p.Gender,
                p.BloodType.ToString(),
                p.PhoneNumber,
                p.Email,
                p.AddressLine,
                p.City,
                p.NationalId,
                p.IsActive,
                p.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<PatientDto>(Error.NotFound("Patient.NotFound", $"Patient '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
