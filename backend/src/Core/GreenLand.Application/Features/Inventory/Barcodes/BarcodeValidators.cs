using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Barcodes;

/// <summary>
/// Shape checks for the barcode and label-template commands.
///
/// The GS1-stock-label rule (a stock label using a DataMatrix should carry the lot or the expiry)
/// stays in <c>LabelTemplate.Create</c>: it is a statement about what makes a template coherent, not
/// about the shape of a request.
/// </summary>
public sealed class AddItemBarcodeCommandValidator : AbstractValidator<AddItemBarcodeCommand>
{
    public AddItemBarcodeCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.UnitsPerScan).GreaterThan(0);
        RuleFor(x => x.Notes).MaximumLength(256);
    }
}

public sealed class DeactivateItemBarcodeCommandValidator : AbstractValidator<DeactivateItemBarcodeCommand>
{
    public DeactivateItemBarcodeCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class CreateLabelTemplateCommandValidator : AbstractValidator<CreateLabelTemplateCommand>
{
    public CreateLabelTemplateCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(128);
        RuleFor(x => x.ArabicName).MaximumLength(128);

        RuleFor(x => x.Purpose).IsInEnum();
        RuleFor(x => x.Symbology).IsInEnum();

        RuleFor(x => x.WidthMm).GreaterThan(0);
        RuleFor(x => x.HeightMm).GreaterThan(0);

        RuleFor(x => x.FooterText).MaximumLength(256);
    }
}

public sealed class SetDefaultLabelTemplateCommandValidator : AbstractValidator<SetDefaultLabelTemplateCommand>
{
    public SetDefaultLabelTemplateCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
