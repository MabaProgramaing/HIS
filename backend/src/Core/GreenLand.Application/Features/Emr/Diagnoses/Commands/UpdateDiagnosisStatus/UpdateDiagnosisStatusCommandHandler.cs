using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Diagnoses.Commands.UpdateDiagnosisStatus;

public sealed class UpdateDiagnosisStatusCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateDiagnosisStatusCommand, Result>
{
    public async Task<Result> Handle(UpdateDiagnosisStatusCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Diagnosis>();

        var diagnosis = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (diagnosis is null)
            return Result.Failure(Error.NotFound("Diagnosis.NotFound", $"Diagnosis '{request.Id}' was not found."));

        diagnosis.ChangeStatus(request.Status);

        repository.Update(diagnosis);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
