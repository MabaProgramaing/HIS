using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Specifications;

public sealed class PayrollBankPaymentLinesByBatchSpec : BaseSpecification<PayrollBankPaymentLine>
{
    public PayrollBankPaymentLinesByBatchSpec(Guid payrollBankBatchId) : base(l => l.PayrollBankBatchId == payrollBankBatchId)
    {
    }
}
