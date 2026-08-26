using FluentValidation;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.GeneratePayrollBankBatch;

public sealed class GeneratePayrollBankBatchCommandValidator : AbstractValidator<GeneratePayrollBankBatchCommand>
{
    public GeneratePayrollBankBatchCommandValidator()
    {
        RuleFor(x => x.PayrollRunId).NotEmpty();
        RuleFor(x => x.FacilityBankAccountId).NotEmpty();
        RuleFor(x => x.BatchNumber).MaximumLength(50);
    }
}
