using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Patients.Specifications;

public sealed class PatientByMrnSpec : BaseSpecification<Patient>
{
    public PatientByMrnSpec(string mrn) : base(p => p.Mrn == mrn)
    {
    }
}
