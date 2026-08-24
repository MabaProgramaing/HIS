using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.FileGrievanceAppeal;

public sealed class FileGrievanceAppealCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<FileGrievanceAppealCommand, Result>
{
    public async Task<Result> Handle(FileGrievanceAppealCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Grievance>();
        var grievance = await repository.GetByIdAsync(request.GrievanceId, cancellationToken);

        if (grievance is null)
            return Result.Failure(Error.NotFound("Grievance.NotFound", $"Grievance '{request.GrievanceId}' was not found."));

        if (grievance.Status is not (GrievanceStatus.Resolved or GrievanceStatus.Dismissed))
            return Result.Failure(Error.Conflict("Grievance.NotAppealable", "Only a resolved or dismissed grievance can be appealed."));

        if (grievance.IsAppealed)
            return Result.Failure(Error.Conflict("Grievance.AlreadyAppealed", "This grievance has already been appealed."));

        grievance.FileAppeal(request.Reason, dateTimeProvider.UtcNow);
        repository.Update(grievance);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
