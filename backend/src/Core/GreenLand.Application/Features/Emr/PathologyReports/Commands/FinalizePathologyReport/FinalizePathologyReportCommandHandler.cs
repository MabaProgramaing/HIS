using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.PathologyReports.Commands.FinalizePathologyReport;

public sealed class FinalizePathologyReportCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<FinalizePathologyReportCommand, Result>
{
    public async Task<Result> Handle(FinalizePathologyReportCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<PathologyReport>();
        var report = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (report is null)
            return Result.Failure(Error.NotFound("PathologyReport.NotFound", $"Pathology report '{request.Id}' was not found."));

        try
        {
            report.Finalize(currentUser.UserId.Value, request.Diagnosis, request.FinalInterpretation, dateTimeProvider.UtcNow);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("PathologyReport.InvalidStatus", ex.Message));
        }

        repository.Update(report);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
