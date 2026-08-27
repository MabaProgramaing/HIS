using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkloadAssessments.Commands.UpdateWorkloadAssessment;

public sealed class UpdateWorkloadAssessmentCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateWorkloadAssessmentCommand, Result>
{
    public async Task<Result> Handle(UpdateWorkloadAssessmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<WorkloadAssessment>();

        var assessment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (assessment is null)
            return Result.Failure(Error.NotFound("WorkloadAssessment.NotFound", $"Workload assessment '{request.Id}' was not found."));

        assessment.SetMetrics(
            request.PatientVolume, request.BedOccupancy, request.Admissions, request.ErVisits, request.Surgeries,
            request.Procedures, request.LabTests, request.ImagingStudies, request.NursingHours,
            request.PatientAcuityScore, request.ServiceDemandIndex, request.Notes);

        repository.Update(assessment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
