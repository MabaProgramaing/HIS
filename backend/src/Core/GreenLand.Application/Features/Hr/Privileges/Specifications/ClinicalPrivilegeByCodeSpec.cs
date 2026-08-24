using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Privileges.Specifications;

public sealed class ClinicalPrivilegeByCodeSpec : BaseSpecification<ClinicalPrivilege>
{
    public ClinicalPrivilegeByCodeSpec(string code) : base(p => p.Code == code)
    {
    }
}
