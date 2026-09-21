using FluentValidation;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierProcurementStatus;

public sealed class SetSupplierProcurementStatusCommandValidator : AbstractValidator<SetSupplierProcurementStatusCommand>
{
    public SetSupplierProcurementStatusCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Reason).MaximumLength(500);
        RuleFor(x => x.Reason).NotEmpty()
            .When(x => x.Status != SupplierProcurementStatus.Approved)
            .WithMessage("A reason is required to hold or blacklist a supplier.");
    }
}
