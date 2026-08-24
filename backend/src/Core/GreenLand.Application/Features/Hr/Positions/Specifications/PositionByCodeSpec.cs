using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Positions.Specifications;

public sealed class PositionByCodeSpec : BaseSpecification<Position>
{
    public PositionByCodeSpec(string code) : base(p => p.Code == code)
    {
    }
}
