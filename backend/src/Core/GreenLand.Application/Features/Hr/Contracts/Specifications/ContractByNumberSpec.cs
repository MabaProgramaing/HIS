using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Contracts.Specifications;

public sealed class ContractByNumberSpec : BaseSpecification<EmploymentContract>
{
    public ContractByNumberSpec(string contractNumber) : base(c => c.ContractNumber == contractNumber)
    {
    }
}
