using GreenLand.Application.Features.Pharmacy.Labels;
using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// What actually prints on a label (spec §26; HIS-103).
///
/// HIS-081 built the template and its own LOG named the gap: "a configured template validates and
/// audits, it does not change what prints". These are the assertions that close it — text, not
/// pixels, because what a pharmacist is responsible for is what the label says.
/// </summary>
public class PharmacyLabelRenderTests
{
    private static LabelContent Content(
        bool hazardous = false, bool refrigerated = false, string? counseling = null) =>
        new(
            PatientName: "Test Patient",
            PatientMrn: "MRN-1",
            PatientNameAr: "مريض تجريبي",
            MedicationName: "Paracetamol",
            MedicationNameAr: "باراسيتامول",
            StrengthDisplay: "500 mg",
            DoseFormName: "Tablet",
            DoseFormNameAr: "قرص",
            Quantity: 20m,
            DoseInstruction: "1 tablet",
            FrequencyInstruction: "four times a day",
            RouteDisplay: "Oral",
            Instructions: "After food",
            LotNumber: "LOT-A",
            ExpiryDate: new DateOnly(2027, 3, 31),
            BeyondUseDate: new DateTimeOffset(2026, 6, 3, 12, 0, 0, TimeSpan.Zero),
            RequiresRefrigeration: refrigerated,
            IsHazardous: hazardous,
            PharmacyLocationName: "Inpatient Pharmacy",
            CounselingLine: counseling,
            LabelSerial: "DISP-2026-000001/01");

    private static PharmacyLabelTemplate Template(
        PharmacyLabelClass labelClass,
        LabelLanguageOrder order = LabelLanguageOrder.EnglishFirst,
        IReadOnlyCollection<LabelBlock>? extra = null)
    {
        var template = PharmacyLabelTemplate.Create("TPL-1", "Template", labelClass, 50m, 30m);

        var blocks = PharmacyLabelTemplate.MandatoryBlocks(labelClass)
            .Concat(extra ?? [])
            .Distinct()
            .ToList();

        template.Update("Template", null, 50m, 30m, order, blocks);

        return template;
    }

    [Fact]
    public void EveryClassRendersItsMandatoryBlocks()
    {
        // The point of a class is what it guarantees. If a class can print without the block that
        // defines it, the class is decoration.
        foreach (var labelClass in Enum.GetValues<PharmacyLabelClass>())
        {
            var template = Template(labelClass);
            var content = Content(hazardous: labelClass is PharmacyLabelClass.Hazardous);

            Assert.Null(PharmacyLabelRenderer.Check(template));

            var blocks = PharmacyLabelRenderer.Render(template, content);
            var rendered = blocks.Select(b => b.Block).ToHashSet();

            foreach (var mandatory in PharmacyLabelTemplate.MandatoryBlocks(labelClass))
            {
                Assert.True(
                    rendered.Contains(mandatory),
                    $"A {labelClass} label rendered without its {mandatory} block.");
            }
        }
    }

    [Fact]
    public void ATemplateMissingAMandatoryBlockCannotBeMade_AndWouldNotPrintIfItExisted()
    {
        // The entity already closes this from both ends: Create seeds the mandatory set for the
        // class, and Update refuses to drop any of it. So no template the API can produce fails the
        // render check — which is the invariant, and worth asserting rather than assuming.
        foreach (var labelClass in Enum.GetValues<PharmacyLabelClass>())
        {
            var fresh = PharmacyLabelTemplate.Create("TPL", "Template", labelClass, 50m, 30m);

            Assert.Null(PharmacyLabelRenderer.Check(fresh));

            Assert.Throws<InvalidOperationException>(() => fresh.Update(
                "Template", null, 50m, 30m, LabelLanguageOrder.EnglishFirst, [LabelBlock.Barcode]));
        }

        // PharmacyLabelRenderer.Check therefore guards one thing only: a row written before the rule
        // existed, or a class whose mandatory set grows later. The query refuses to print such a
        // label rather than dropping the block quietly, which is why the check stays.
        var hazardous = PharmacyLabelTemplate.MandatoryBlocks(PharmacyLabelClass.Hazardous);

        Assert.Contains(LabelBlock.HazardWarning, hazardous);
        Assert.Contains(LabelBlock.PatientIdentifiers, hazardous);
    }

    [Fact]
    public void ABlockTheTemplateDoesNotCarry_DoesNotPrint()
    {
        // The whole point of HIS-103: turning the counselling line off turns it off.
        var withCounseling = Template(
            PharmacyLabelClass.OutpatientPrescription, extra: [LabelBlock.CounselingLine]);

        var content = Content(counseling: "Take with a full glass of water.");

        Assert.Contains(
            PharmacyLabelRenderer.Render(withCounseling, content),
            b => b.Block == LabelBlock.CounselingLine);

        var without = Template(PharmacyLabelClass.OutpatientPrescription);

        Assert.DoesNotContain(
            PharmacyLabelRenderer.Render(without, content),
            b => b.Block == LabelBlock.CounselingLine);
    }

    [Fact]
    public void ArabicFirstPutsTheArabicLineFirst()
    {
        var english = Template(PharmacyLabelClass.OutpatientPrescription);
        var arabic = Template(PharmacyLabelClass.OutpatientPrescription, LabelLanguageOrder.ArabicFirst);
        var content = Content();

        var englishPatient = PharmacyLabelRenderer.Render(english, content)
            .Single(b => b.Block == LabelBlock.PatientIdentifiers);

        var arabicPatient = PharmacyLabelRenderer.Render(arabic, content)
            .Single(b => b.Block == LabelBlock.PatientIdentifiers);

        // The language a nurse reads first is the one they act on, so which leads is the setting.
        Assert.Equal("Test Patient", englishPatient.Lines[0]);
        Assert.Equal("مريض تجريبي", englishPatient.Lines[1]);

        Assert.Equal("مريض تجريبي", arabicPatient.Lines[0]);
        Assert.Equal("Test Patient", arabicPatient.Lines[1]);

        // The MRN is not a language; it stays last either way.
        Assert.Equal("MRN: MRN-1", englishPatient.Lines[^1]);
        Assert.Equal("MRN: MRN-1", arabicPatient.Lines[^1]);
    }

    [Fact]
    public void TheStorageLineSaysWhichStorage_AndIsBilingual()
    {
        var template = Template(PharmacyLabelClass.Compounded);

        var ambient = PharmacyLabelRenderer.Render(template, Content())
            .Single(b => b.Block == LabelBlock.StorageLine);

        var cold = PharmacyLabelRenderer.Render(template, Content(refrigerated: true))
            .Single(b => b.Block == LabelBlock.StorageLine);

        Assert.Contains("25", ambient.Lines[0]);
        Assert.Contains("2-8", cold.Lines[0]);
        Assert.Equal(2, cold.Lines.Count);
        Assert.Contains("٨", cold.Lines[1]);
    }

    [Fact]
    public void ABlockWithNothingToSayIsLeftOff()
    {
        var template = Template(PharmacyLabelClass.InpatientUnitDose);

        var content = Content() with { LotNumber = null, ExpiryDate = null };

        // "Lot:" with nothing beside it reads as a missing lot, which is worse than no line.
        Assert.DoesNotContain(
            PharmacyLabelRenderer.Render(template, content),
            b => b.Block == LabelBlock.LotAndExpiry);
    }

    [Fact]
    public void TheHazardWarningPrintsOnlyForSomethingHazardous()
    {
        var template = Template(PharmacyLabelClass.Hazardous);

        Assert.Contains(
            PharmacyLabelRenderer.Render(template, Content(hazardous: true)),
            b => b.Block == LabelBlock.HazardWarning);

        // A template that carries the block over non-hazardous content prints no warning rather than
        // an empty one — crying wolf on an ordinary label is its own harm.
        Assert.DoesNotContain(
            PharmacyLabelRenderer.Render(template, Content(hazardous: false)),
            b => b.Block == LabelBlock.HazardWarning);
    }

    [Fact]
    public void WithNoTemplateAtAll_EveryBlockTheDataSupportsRenders()
    {
        // The fallback, named rather than inherited by accident: this is what the query did before a
        // pharmacy template existed for the class.
        var blocks = PharmacyLabelRenderer.RenderFallback(
            Content(hazardous: true, refrigerated: true, counseling: "Ask the pharmacist."));

        var rendered = blocks.Select(b => b.Block).ToList();

        Assert.Contains(LabelBlock.PatientIdentifiers, rendered);
        Assert.Contains(LabelBlock.Barcode, rendered);
        Assert.Contains(LabelBlock.LotAndExpiry, rendered);
        Assert.Contains(LabelBlock.BeyondUseDate, rendered);
        Assert.Contains(LabelBlock.StorageLine, rendered);
        Assert.Contains(LabelBlock.HazardWarning, rendered);
        Assert.Contains(LabelBlock.PharmacyIdentity, rendered);
        Assert.Contains(LabelBlock.Directions, rendered);
        Assert.Contains(LabelBlock.CounselingLine, rendered);

        // English leads when nobody has said otherwise.
        Assert.Equal("Test Patient", blocks.Single(b => b.Block == LabelBlock.PatientIdentifiers).Lines[0]);
    }

    [Fact]
    public void BlocksRenderInAStableOrder_WhateverOrderTheSwitchesWereSetIn()
    {
        var template = Template(PharmacyLabelClass.OutpatientPrescription, extra: [LabelBlock.CounselingLine]);

        var blocks = PharmacyLabelRenderer.Render(template, Content(counseling: "Ask the pharmacist."))
            .Select(b => (int)b.Block)
            .ToList();

        // Two labels of the same class read in the same sequence however the template was edited.
        Assert.Equal(blocks.OrderBy(b => b).ToList(), blocks);
    }

    [Fact]
    public void TheDirectionsCarryTheMedicine_TheDose_AndTheQuantity()
    {
        var template = Template(PharmacyLabelClass.OutpatientPrescription);

        var directions = PharmacyLabelRenderer.Render(template, Content())
            .Single(b => b.Block == LabelBlock.Directions);

        Assert.Equal("Paracetamol 500 mg Tablet", directions.Lines[0]);
        Assert.Equal("باراسيتامول 500 mg قرص", directions.Lines[1]);
        Assert.Contains("1 tablet four times a day Oral", directions.Lines);
        Assert.Contains("After food", directions.Lines);
        Assert.Contains("Qty: 20", directions.Lines);
    }
}
