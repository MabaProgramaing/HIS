using FluentValidation;

namespace GreenLand.Application.Features.Hr.Training.Courses.Queries.ListCourses;

public sealed class ListCoursesQueryValidator : AbstractValidator<ListCoursesQuery>
{
    public ListCoursesQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
