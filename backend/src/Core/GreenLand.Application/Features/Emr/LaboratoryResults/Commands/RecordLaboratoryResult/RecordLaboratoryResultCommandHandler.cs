using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Commands.RecordLaboratoryResult;

public sealed class RecordLaboratoryResultCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RecordLaboratoryResultCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordLaboratoryResultCommand request, CancellationToken cancellationToken)
    {
        var orderExists = await dbContext.ClinicalOrders.AsNoTracking()
            .AnyAsync(o => o.Id == request.ClinicalOrderId && o.PatientId == request.PatientId, cancellationToken);

        if (!orderExists)
            return Result.Failure<Guid>(Error.Validation("LaboratoryResult.InvalidOrder", "The specified order does not exist for this patient."));

        var result = LaboratoryResult.Create(
            request.PatientId,
            request.ClinicalOrderId,
            request.Domain,
            request.TestName,
            request.Panel,
            request.SpecimenInfo,
            request.CollectedAt,
            request.ResultedAt,
            request.NumericResult,
            request.TextResult,
            request.Unit,
            request.ReferenceRange,
            request.AbnormalFlag,
            request.CriticalFlag,
            request.Interpretation,
            request.PerformingLaboratory,
            request.Comments);

        var repository = unitOfWork.Repository<LaboratoryResult>();
        await repository.AddAsync(result, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(result.Id);
    }
}
