using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.NumberingSequences.Specifications;

public sealed class ActiveNumberingSequenceSpec : BaseSpecification<NumberingSequence>
{
    public ActiveNumberingSequenceSpec(NumberingSequenceType sequenceType, Guid? facilityId)
        : base(s => s.SequenceType == sequenceType && s.FacilityId == facilityId && s.IsActive)
    {
    }
}
