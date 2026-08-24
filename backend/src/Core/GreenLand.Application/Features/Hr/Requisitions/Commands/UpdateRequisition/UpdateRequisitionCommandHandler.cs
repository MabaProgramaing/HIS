using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.UpdateRequisition;

public sealed class UpdateRequisitionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateRequisitionCommand, Result>
{
    public async Task<Result> Handle(UpdateRequisitionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RecruitmentRequisition>();

        var requisition = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("Requisition.NotFound", $"Requisition '{request.Id}' was not found."));

        if (requisition.Status != RequisitionStatus.Draft)
            return Result.Failure(Error.Conflict("Requisition.NotDraft", "Only a draft requisition's terms can be edited directly."));

        requisition.UpdateDraftTerms(
            request.RequisitionType,
            request.ReplacementEmployeeId,
            request.VacancyCount,
            request.Justification,
            request.Budget,
            request.ExpectedSalaryMin,
            request.ExpectedSalaryMax,
            request.HiringManagerId,
            request.RecruiterId,
            request.Priority,
            request.RequiredHireDate,
            request.RecruitmentChannel);

        repository.Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
