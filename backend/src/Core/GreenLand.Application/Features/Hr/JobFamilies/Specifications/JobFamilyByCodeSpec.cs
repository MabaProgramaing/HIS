using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.JobFamilies.Specifications;

public sealed class JobFamilyByCodeSpec : BaseSpecification<JobFamily>
{
    public JobFamilyByCodeSpec(string code) : base(f => f.Code == code)
    {
    }
}
