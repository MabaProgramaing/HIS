using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Competencies.Specifications;

public sealed class CompetencyByCodeSpec : BaseSpecification<Competency>
{
    public CompetencyByCodeSpec(string code) : base(c => c.Code == code)
    {
    }
}
