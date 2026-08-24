using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ImagingStudies.Commands.RecordImagingReport;

public sealed class RecordImagingReportCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordImagingReportCommand, Result>
{
    public async Task<Result> Handle(RecordImagingReportCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<ImagingStudy>();
        var study = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (study is null)
            return Result.Failure(Error.NotFound("ImagingStudy.NotFound", $"Imaging study '{request.Id}' was not found."));

        try
        {
            study.RecordReport(currentUser.UserId.Value, request.Report, request.Impression, request.Findings, dateTimeProvider.UtcNow);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("ImagingStudy.InvalidStatus", ex.Message));
        }

        repository.Update(study);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
