using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Candidates.Specifications;

public sealed class CandidateByNumberSpec : BaseSpecification<Candidate>
{
    public CandidateByNumberSpec(string candidateNumber) : base(c => c.CandidateNumber == candidateNumber)
    {
    }
}
