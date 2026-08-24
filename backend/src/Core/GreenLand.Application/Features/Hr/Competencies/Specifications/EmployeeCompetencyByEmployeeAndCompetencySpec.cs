using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Competencies.Specifications;

public sealed class EmployeeCompetencyByEmployeeAndCompetencySpec : BaseSpecification<EmployeeCompetency>
{
    public EmployeeCompetencyByEmployeeAndCompetencySpec(Guid employeeId, Guid competencyId)
        : base(e => e.EmployeeId == employeeId && e.CompetencyId == competencyId)
    {
    }
}
