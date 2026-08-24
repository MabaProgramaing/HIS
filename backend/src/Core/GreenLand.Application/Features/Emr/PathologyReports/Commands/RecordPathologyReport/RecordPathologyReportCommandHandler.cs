using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.PathologyReports.Commands.RecordPathologyReport;

public sealed class RecordPathologyReportCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RecordPathologyReportCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordPathologyReportCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        var report = PathologyReport.Create(
            request.PatientId,
            request.SpecimenDescription,
            request.ClinicalOrderId,
            request.CollectedAt,
            request.GrossDescription,
            request.MicroscopicDescription);

        var repository = unitOfWork.Repository<PathologyReport>();
        await repository.AddAsync(report, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(report.Id);
    }
}
