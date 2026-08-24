using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Jobs.Specifications;

public sealed class JobByCodeSpec : BaseSpecification<Job>
{
    public JobByCodeSpec(string code) : base(j => j.Code == code)
    {
    }
}
