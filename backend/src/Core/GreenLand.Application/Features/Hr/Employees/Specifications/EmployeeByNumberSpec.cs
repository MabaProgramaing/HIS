using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Employees.Specifications;

public sealed class EmployeeByNumberSpec : BaseSpecification<Employee>
{
    public EmployeeByNumberSpec(string employeeNumber) : base(e => e.EmployeeNumber == employeeNumber)
    {
    }
}
