using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Organizations.Specifications;

public sealed class OrganizationByCodeSpec : BaseSpecification<Organization>
{
    public OrganizationByCodeSpec(string code) : base(o => o.Code == code)
    {
    }
}
