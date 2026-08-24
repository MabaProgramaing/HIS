using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Shifts.Specifications;

public sealed class ShiftByCodeSpec : BaseSpecification<Shift>
{
    public ShiftByCodeSpec(string code) : base(s => s.Code == code)
    {
    }
}
