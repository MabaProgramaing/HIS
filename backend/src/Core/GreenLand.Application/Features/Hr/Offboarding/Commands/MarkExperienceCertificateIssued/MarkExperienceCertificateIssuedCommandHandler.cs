using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.MarkExperienceCertificateIssued;

public sealed class MarkExperienceCertificateIssuedCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<MarkExperienceCertificateIssuedCommand, Result>
{
    public async Task<Result> Handle(MarkExperienceCertificateIssuedCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OffboardingCase>();
        var offboardingCase = await repository.GetByIdAsync(request.CaseId, cancellationToken);

        if (offboardingCase is null)
            return Result.Failure(Error.NotFound("OffboardingCase.NotFound", $"Offboarding case '{request.CaseId}' was not found."));

        if (offboardingCase.Status == OffboardingCaseStatus.Closed)
            return Result.Failure(Error.Conflict("OffboardingCase.Closed", "Cannot record the experience certificate on a closed case."));

        offboardingCase.MarkExperienceCertificateIssued();
        repository.Update(offboardingCase);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
