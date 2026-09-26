using FluentValidation;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.ResolveReceiptDiscrepancy;

public sealed class ResolveReceiptDiscrepancyCommandValidator : AbstractValidator<ResolveReceiptDiscrepancyCommand>
{
    public ResolveReceiptDiscrepancyCommandValidator()
    {
        RuleFor(x => x.GoodsReceiptId).NotEmpty();
        RuleFor(x => x.DiscrepancyId).NotEmpty();
        RuleFor(x => x.Resolution).IsInEnum();
        RuleFor(x => x.ResolutionNote).MaximumLength(1024);
    }
}
