using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Links one <see cref="EmployeeDependent"/> onto an <see cref="InsuranceEnrollment"/> -- a plain
/// child row (no lifecycle of its own beyond existing/removed), matching how <see cref="CandidateEducation"/>
/// attaches to <see cref="Candidate"/>.</summary>
public sealed class InsuranceEnrollmentDependent : AuditableEntity
{
    public Guid InsuranceEnrollmentId { get; private set; }

    public Guid EmployeeDependentId { get; private set; }

    private InsuranceEnrollmentDependent()
    {
    }

    public static InsuranceEnrollmentDependent Create(Guid insuranceEnrollmentId, Guid employeeDependentId)
    {
        if (insuranceEnrollmentId == Guid.Empty)
            throw new ArgumentException("Insurance enrollment is required.", nameof(insuranceEnrollmentId));

        if (employeeDependentId == Guid.Empty)
            throw new ArgumentException("Dependent is required.", nameof(employeeDependentId));

        return new InsuranceEnrollmentDependent
        {
            InsuranceEnrollmentId = insuranceEnrollmentId,
            EmployeeDependentId = employeeDependentId
        };
    }
}
