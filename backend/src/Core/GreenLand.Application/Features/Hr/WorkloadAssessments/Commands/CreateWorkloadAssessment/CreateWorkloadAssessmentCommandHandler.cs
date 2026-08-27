using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkloadAssessments.Commands.CreateWorkloadAssessment;

public sealed class CreateWorkloadAssessmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateWorkloadAssessmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWorkloadAssessmentCommand request, CancellationToken cancellationToken)
    {
        var orgUnitExists = await dbContext.OrgUnits.AsNoTracking().AnyAsync(u => u.Id == request.OrgUnitId, cancellationToken);

        if (!orgUnitExists)
            return Result.Failure<Guid>(Error.Validation("WorkloadAssessment.InvalidOrgUnit", "The specified org unit does not exist."));

        var assessment = WorkloadAssessment.Create(
            request.OrgUnitId, request.PeriodStart, request.PeriodEnd, request.PatientVolume, request.BedOccupancy,
            request.Admissions, request.ErVisits, request.Surgeries, request.Procedures, request.LabTests,
            request.ImagingStudies, request.NursingHours, request.PatientAcuityScore, request.ServiceDemandIndex, request.Notes);

        var repository = unitOfWork.Repository<WorkloadAssessment>();
        await repository.AddAsync(assessment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(assessment.Id);
    }
}
