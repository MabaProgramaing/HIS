using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Disposals;

/// <summary>
/// Shape checks for the disposal commands. Lengths mirror <c>DisposalRequestConfiguration</c>
/// exactly — a validator that disagrees with its column is worse than none, because it rejects
/// input the database would have accepted.
/// </summary>
public sealed class CreateDisposalRequestCommandValidator : AbstractValidator<CreateDisposalRequestCommand>
{
    public CreateDisposalRequestCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);

        RuleFor(x => x.Reason).IsInEnum();
        RuleFor(x => x.Method).IsInEnum();
        RuleFor(x => x.SourceStockStatus).IsInEnum();

        RuleFor(x => x.Justification).NotEmpty().MaximumLength(1024);
        RuleFor(x => x.Notes).MaximumLength(1024);
        RuleFor(x => x.EstimatedValue).GreaterThanOrEqualTo(0).When(x => x.EstimatedValue.HasValue);
    }
}

public sealed class SubmitDisposalRequestCommandValidator : AbstractValidator<SubmitDisposalRequestCommand>
{
    public SubmitDisposalRequestCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class ApproveDisposalRequestCommandValidator : AbstractValidator<ApproveDisposalRequestCommand>
{
    public ApproveDisposalRequestCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class RejectDisposalRequestCommandValidator : AbstractValidator<RejectDisposalRequestCommand>
{
    public RejectDisposalRequestCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(512);
    }
}

public sealed class RecordDisposalCommandValidator : AbstractValidator<RecordDisposalCommand>
{
    public RecordDisposalCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.DestructionCertificateReference).MaximumLength(128);
    }
}

public sealed class CancelDisposalRequestCommandValidator : AbstractValidator<CancelDisposalRequestCommand>
{
    public CancelDisposalRequestCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
