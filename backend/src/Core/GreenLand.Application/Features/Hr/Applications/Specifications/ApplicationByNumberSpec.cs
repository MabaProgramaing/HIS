using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Applications.Specifications;

public sealed class ApplicationByNumberSpec : BaseSpecification<JobApplication>
{
    public ApplicationByNumberSpec(string applicationNumber) : base(a => a.ApplicationNumber == applicationNumber)
    {
    }
}
