using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Requisitions.Specifications;

public sealed class RequisitionByNumberSpec : BaseSpecification<RecruitmentRequisition>
{
    public RequisitionByNumberSpec(string requisitionNumber) : base(r => r.RequisitionNumber == requisitionNumber)
    {
    }
}
