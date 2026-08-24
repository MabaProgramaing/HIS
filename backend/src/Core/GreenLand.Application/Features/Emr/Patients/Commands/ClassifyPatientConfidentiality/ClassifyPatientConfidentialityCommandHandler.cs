using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Patients.Commands.ClassifyPatientConfidentiality;

public sealed class ClassifyPatientConfidentialityCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ClassifyPatientConfidentialityCommand, Result>
{
    public async Task<Result> Handle(ClassifyPatientConfidentialityCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Patient>();
        var patient = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (patient is null)
            return Result.Failure(Error.NotFound("Patient.NotFound", $"Patient '{request.Id}' was not found."));

        patient.ClassifyConfidentiality(request.Level);

        repository.Update(patient);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
