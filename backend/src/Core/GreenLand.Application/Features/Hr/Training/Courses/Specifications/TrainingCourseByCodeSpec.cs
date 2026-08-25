using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Training.Courses.Specifications;

public sealed class TrainingCourseByCodeSpec : BaseSpecification<TrainingCourse>
{
    public TrainingCourseByCodeSpec(string code) : base(c => c.Code == code)
    {
    }
}
