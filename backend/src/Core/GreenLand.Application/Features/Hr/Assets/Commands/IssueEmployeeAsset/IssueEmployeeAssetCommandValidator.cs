using FluentValidation;

namespace GreenLand.Application.Features.Hr.Assets.Commands.IssueEmployeeAsset;

public sealed class IssueEmployeeAssetCommandValidator : AbstractValidator<IssueEmployeeAssetCommand>
{
    public IssueEmployeeAssetCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.AssetType).IsInEnum();
        RuleFor(x => x.Condition).IsInEnum();
        RuleFor(x => x.AssetName).MaximumLength(200);
        RuleFor(x => x.SerialNumber).MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.ReturnDueDate).GreaterThanOrEqualTo(x => x.IssueDate).When(x => x.ReturnDueDate is not null);
    }
}
