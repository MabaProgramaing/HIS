using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.JobGrades.Specifications;

public sealed class JobGradeByCodeSpec : BaseSpecification<JobGrade>
{
    public JobGradeByCodeSpec(string code) : base(g => g.Code == code)
    {
    }
}
