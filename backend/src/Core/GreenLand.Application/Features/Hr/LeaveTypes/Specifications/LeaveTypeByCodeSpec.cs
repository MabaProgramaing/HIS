using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.LeaveTypes.Specifications;

public sealed class LeaveTypeByCodeSpec : BaseSpecification<LeaveType>
{
    public LeaveTypeByCodeSpec(string code) : base(t => t.Code == code)
    {
    }
}
