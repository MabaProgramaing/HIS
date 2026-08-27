using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.PathologyReports.Commands.AmendPathologyReport;

public sealed class AmendPathologyReportCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AmendPathologyReportCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AmendPathologyReportCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var reportRepository = unitOfWork.Repository<PathologyReport>();
        var report = await reportRepository.GetByIdAsync(request.PathologyReportId, cancellationToken);

        if (report is null)
            return Result.Failure<Guid>(Error.NotFound("PathologyReport.NotFound", $"Pathology report '{request.PathologyReportId}' was not found."));

        try
        {
            report.Amend();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("PathologyReport.InvalidStatus", ex.Message));
        }

        reportRepository.Update(report);

        var amendment = PathologyReportAmendment.Create(
            request.PathologyReportId, request.AmendedText, request.Reason, currentUser.UserId.Value, dateTimeProvider.UtcNow);

        var amendmentRepository = unitOfWork.Repository<PathologyReportAmendment>();
        await amendmentRepository.AddAsync(amendment, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(amendment.Id);
    }
}
