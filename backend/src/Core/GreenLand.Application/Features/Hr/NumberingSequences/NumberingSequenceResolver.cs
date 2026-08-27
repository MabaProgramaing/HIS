using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.NumberingSequences.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.NumberingSequences;

/// <summary>
/// Spec §129 "Numbering Sequences" -- the one place <see cref="HireEmployeeCommandHandler"/>,
/// <see cref="CreateRequisitionCommandHandler"/>, and <see cref="GeneratePayrollBankBatchCommandHandler"/> all
/// go to auto-generate a number when the caller didn't supply one. Resolution order: an active
/// facility-specific sequence for <paramref name="facilityId"/>, falling back to an active company-wide
/// sequence (<c>FacilityId == null</c>), failing cleanly if neither exists rather than silently inventing a
/// number with no sequence configured. A plain static helper, matching <c>FinalSettlementCalculator</c>'s own
/// "callable engine, not a service" shape -- every caller already has <see cref="IUnitOfWork"/> injected. Does
/// not call SaveChangesAsync; the calling handler's own single save commits the sequence's incremented
/// <see cref="NumberingSequence.NextValue"/> alongside whatever entity it's numbering, as one atomic unit.
/// </summary>
public static class NumberingSequenceResolver
{
    public static async Task<Result<string>> GenerateNumberAsync(
        IUnitOfWork unitOfWork,
        NumberingSequenceType sequenceType,
        Guid? facilityId,
        string errorCodePrefix,
        string fieldLabel,
        CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<NumberingSequence>();

        NumberingSequence? sequence = null;

        if (facilityId is not null)
            sequence = await repository.FirstOrDefaultAsync(new ActiveNumberingSequenceSpec(sequenceType, facilityId), cancellationToken);

        sequence ??= await repository.FirstOrDefaultAsync(new ActiveNumberingSequenceSpec(sequenceType, null), cancellationToken);

        if (sequence is null)
        {
            return Result.Failure<string>(Error.Validation(
                $"{errorCodePrefix}.NoNumberingSequence",
                $"No {fieldLabel} was supplied and no active numbering sequence (facility-specific or company-wide) is configured to generate one."));
        }

        var number = sequence.GenerateNext();
        repository.Update(sequence);

        return Result.Success(number);
    }
}
