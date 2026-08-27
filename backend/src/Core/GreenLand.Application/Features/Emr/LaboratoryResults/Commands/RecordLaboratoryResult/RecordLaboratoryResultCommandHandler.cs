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

        // Structured entry (policy §12): the lab-test definition resolves the test-name/unit/
        // reference-range snapshots; the definition id stays the authoritative relationship.
        var testName = request.TestName;
        var unit = request.Unit;
        var referenceRange = request.ReferenceRange;
        if (request.LabTestDefinitionId is { } labTestDefinitionId)
        {
            var definition = await dbContext.LabTestDefinitions.AsNoTracking()
                .FirstOrDefaultAsync(l => l.Id == labTestDefinitionId && l.IsActive, cancellationToken);
            if (definition is null)
                return Result.Failure<Guid>(Error.Validation(
                    "LaboratoryResult.InvalidTest", "The selected test is not an active catalog entry."));

            testName = definition.NameEn;
            unit ??= definition.DefaultUnitCode;
            if (referenceRange is null && (definition.ReferenceRangeLow is not null || definition.ReferenceRangeHigh is not null))
                referenceRange = $"{definition.ReferenceRangeLow ?? "?"} - {definition.ReferenceRangeHigh ?? "?"}";
        }

        if (string.IsNullOrWhiteSpace(testName))
            return Result.Failure<Guid>(Error.Validation(
                "LaboratoryResult.TestRequired", "Either a lab-test reference or a test name is required."));

        var result = LaboratoryResult.Create(
            request.PatientId,
            request.ClinicalOrderId,
            request.Domain,
            testName,
            request.Panel,
            request.SpecimenInfo,
            request.CollectedAt,
            request.ResultedAt,
            request.NumericResult,
            request.TextResult,
            unit,
            referenceRange,
            request.AbnormalFlag,
            request.CriticalFlag,
            request.Interpretation,
            request.PerformingLaboratory,
            request.Comments,
            request.LabTestDefinitionId);

        var repository = unitOfWork.Repository<LaboratoryResult>();
        await repository.AddAsync(result, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(result.Id);
    }
}
