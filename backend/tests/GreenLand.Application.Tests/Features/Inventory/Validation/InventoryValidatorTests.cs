using FluentValidation;
using GreenLand.Application.Features.Inventory.Barcodes;
using GreenLand.Application.Features.Inventory.ColdChain;
using GreenLand.Application.Features.Inventory.Consignment;
using GreenLand.Application.Features.Inventory.Disposals;
using GreenLand.Application.Features.Inventory.Recalls;
using GreenLand.Application.Features.Inventory.Replenishment;
using GreenLand.Application.Features.Inventory.Returns;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Validation;

/// <summary>
/// These commands had no validator, which meant an over-length string was not rejected anywhere: the
/// handlers check existence, the aggregates check invariants, and neither checks field length. The
/// value went to EF, hit a column narrower than the input, and came back as a 500 rather than a 400 —
/// <c>ExceptionHandlingBehavior</c> logs and rethrows, and nothing in the API handles
/// <c>DbUpdateException</c>.
///
/// The lengths asserted here are the ones in the EF configurations. A validator that disagrees with
/// its column is worse than none, because it rejects input the database would have taken — so these
/// tests exist as much to pin the numbers together as to prove the rule fires.
/// </summary>
public class InventoryValidatorTests
{
    private static void AssertRejects<T>(AbstractValidator<T> validator, T command, string property)
    {
        var result = validator.Validate(command);

        Assert.False(result.IsValid, $"expected {property} to be rejected");
        Assert.Contains(result.Errors, e => e.PropertyName == property);
    }

    private static void AssertAccepts<T>(AbstractValidator<T> validator, T command)
    {
        var result = validator.Validate(command);

        Assert.True(result.IsValid, "expected a valid command; errors: "
                                    + string.Join(", ", result.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}")));
    }

    // ---- The certain crash --------------------------------------------------------------------

    [Fact]
    public void ConsignmentLine_RejectsACurrencyCodeLongerThanTheColumn()
    {
        // The column is three characters and the domain never checked the length, so a four-character
        // code was a guaranteed 500. This is the case the whole pass was worth doing for.
        var command = new AddConsignmentLineCommand(Guid.NewGuid(), Guid.NewGuid(), 10m, "JODX");

        AssertRejects(new AddConsignmentLineCommandValidator(), command, nameof(command.CurrencyCode));
    }

    [Fact]
    public void ConsignmentLine_AcceptsAThreeLetterCurrencyCode()
    {
        var command = new AddConsignmentLineCommand(Guid.NewGuid(), Guid.NewGuid(), 10m, "JOD");

        AssertAccepts(new AddConsignmentLineCommandValidator(), command);
    }

    [Fact]
    public void ConsignmentLine_RejectsAnEmptyCurrencyCode()
    {
        var command = new AddConsignmentLineCommand(Guid.NewGuid(), Guid.NewGuid(), 10m, "");

        AssertRejects(new AddConsignmentLineCommandValidator(), command, nameof(command.CurrencyCode));
    }

    [Fact]
    public void ConsignmentLine_RejectsANegativeUnitPrice()
    {
        var command = new AddConsignmentLineCommand(Guid.NewGuid(), Guid.NewGuid(), -1m, "JOD");

        AssertRejects(new AddConsignmentLineCommandValidator(), command, nameof(command.UnitPrice));
    }

    // ---- Over-length strings, one per feature -------------------------------------------------

    [Fact]
    public void Return_RejectsAReasonLongerThanTheColumn()
    {
        var command = new CreateReturnCommand(
            ReturnType.DepartmentToWarehouse, Guid.NewGuid(), 1m, Guid.NewGuid(), new string('x', 513));

        AssertRejects(new CreateReturnCommandValidator(), command, nameof(command.Reason));
    }

    [Fact]
    public void Return_AcceptsAReasonAtExactlyTheColumnLength()
    {
        var command = new CreateReturnCommand(
            ReturnType.DepartmentToWarehouse, Guid.NewGuid(), 1m, Guid.NewGuid(), new string('x', 512));

        AssertAccepts(new CreateReturnCommandValidator(), command);
    }

    [Fact]
    public void Disposal_RejectsAJustificationLongerThanTheColumn()
    {
        var command = new CreateDisposalRequestCommand(
            Guid.NewGuid(), 1m, Guid.NewGuid(), DisposalReason.Expired,
            DisposalMethod.Incineration, new string('x', 1025));

        AssertRejects(new CreateDisposalRequestCommandValidator(), command, nameof(command.Justification));
    }

    [Fact]
    public void Recall_RejectsANoticeLongerThanTheColumn()
    {
        var command = new CreateProductRecallCommand(
            Guid.NewGuid(), RecallSource.Manufacturer, RecallClassification.ClassI, "Sterility breach.",
            NoticeText: new string('x', 4001));

        AssertRejects(new CreateProductRecallCommandValidator(), command, nameof(command.NoticeText));
    }

    [Fact]
    public void Barcode_RejectsACodeLongerThanTheColumn()
    {
        var command = new AddItemBarcodeCommand(Guid.NewGuid(), new string('9', 65));

        AssertRejects(new AddItemBarcodeCommandValidator(), command, nameof(command.Code));
    }

    [Fact]
    public void KanbanBin_RejectsABinCodeLongerThanTheColumn()
    {
        var command = new CreateKanbanBinCommand(Guid.NewGuid(), new string('B', 33), 10m);

        AssertRejects(new CreateKanbanBinCommandValidator(), command, nameof(command.BinCode));
    }

    [Fact]
    public void ColdChain_RejectsReviewNotesLongerThanTheColumn()
    {
        var command = new ReviewTemperatureExcursionCommand(Guid.NewGuid(), true, new string('x', 2049));

        AssertRejects(new ReviewTemperatureExcursionCommandValidator(), command, nameof(command.ReviewNotes));
    }

    // ---- Other shape rules --------------------------------------------------------------------

    [Fact]
    public void ColdChain_RejectsAReadingOutsideAnyPlausibleRange()
    {
        // Catching a mistyped reading before the handler opens a transaction is the point of
        // repeating this bound here.
        var command = new RecordTemperatureReadingCommand(Guid.NewGuid(), 450m);

        AssertRejects(new RecordTemperatureReadingCommandValidator(), command, nameof(command.TemperatureCelsius));
    }

    [Fact]
    public void ColdChain_AcceptsAFreezerReading()
    {
        var command = new RecordTemperatureReadingCommand(Guid.NewGuid(), -25m);

        AssertAccepts(new RecordTemperatureReadingCommandValidator(), command);
    }

    [Fact]
    public void ColdChain_RequiresAnAssessmentToStateItsReasoning()
    {
        var command = new ReviewTemperatureExcursionCommand(Guid.NewGuid(), true, "   ");

        AssertRejects(new ReviewTemperatureExcursionCommandValidator(), command, nameof(command.ReviewNotes));
    }

    [Fact]
    public void Return_RejectsANonPositiveQuantity()
    {
        var command = new CreateReturnCommand(
            ReturnType.DepartmentToWarehouse, Guid.NewGuid(), 0m, Guid.NewGuid(), "Ward over-ordered.");

        AssertRejects(new CreateReturnCommandValidator(), command, nameof(command.Quantity));
    }

    [Fact]
    public void Return_RejectsAnEmptyItemId()
    {
        var command = new CreateReturnCommand(
            ReturnType.DepartmentToWarehouse, Guid.Empty, 1m, Guid.NewGuid(), "Ward over-ordered.");

        AssertRejects(new CreateReturnCommandValidator(), command, nameof(command.ItemId));
    }

    [Fact]
    public void ConsignmentAgreement_RejectsAnEndBeforeItsStart()
    {
        var command = new CreateConsignmentAgreementCommand(
            Guid.NewGuid(), Guid.NewGuid(), ConsignmentModel.Consignment,
            new DateOnly(2026, 6, 1), new DateOnly(2026, 1, 1));

        AssertRejects(new CreateConsignmentAgreementCommandValidator(), command, nameof(command.EffectiveTo));
    }

    [Fact]
    public void LabelTemplate_RejectsANonPositiveSize()
    {
        var command = new CreateLabelTemplateCommand(
            "STK", "Stock", LabelPurpose.StockLabel, LabelSymbology.Code128, 0m, 30m);

        AssertRejects(new CreateLabelTemplateCommandValidator(), command, nameof(command.WidthMm));
    }
}
