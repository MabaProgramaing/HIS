using GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Commands.PublishClinicalNoteTemplateVersion;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalNoteTemplates;

public class PublishTemplateVersionValidatorTests
{
    private readonly PublishClinicalNoteTemplateVersionCommandValidator _validator = new();

    private bool IsValid(string json) =>
        _validator.Validate(new PublishClinicalNoteTemplateVersionCommand(Guid.NewGuid(), json)).IsValid;

    [Fact]
    public void WellFormedSchema_Passes()
    {
        Assert.True(IsValid(
            """
            [
              {"id": "chiefComplaint", "label": "Chief Complaint", "type": "Text", "required": true},
              {"id": "painScore", "label": "Pain score", "type": "Numeric", "required": false},
              {"id": "disposition", "label": "Disposition", "type": "Dropdown", "required": true,
               "options": ["Discharge", "Admit", "Transfer"]}
            ]
            """));
    }

    [Fact]
    public void EmptyArray_Fails()
    {
        Assert.False(IsValid("[]"));
    }

    [Fact]
    public void UnsupportedType_Fails()
    {
        Assert.False(IsValid("""[{"id": "x", "label": "X", "type": "Signature", "required": false}]"""));
    }

    [Fact]
    public void DuplicateId_Fails()
    {
        Assert.False(IsValid(
            """
            [
              {"id": "a", "label": "A", "type": "Text"},
              {"id": "A", "label": "A again", "type": "Text"}
            ]
            """));
    }

    [Fact]
    public void DropdownWithoutOptions_Fails()
    {
        Assert.False(IsValid("""[{"id": "d", "label": "D", "type": "Dropdown", "required": true}]"""));
    }

    [Fact]
    public void RadioWithSingleOption_Fails()
    {
        Assert.False(IsValid("""[{"id": "r", "label": "R", "type": "Radio", "options": ["only one"]}]"""));
    }

    [Fact]
    public void MissingLabel_Fails()
    {
        Assert.False(IsValid("""[{"id": "x", "type": "Text"}]"""));
    }

    [Fact]
    public void NotJson_Fails()
    {
        Assert.False(IsValid("chief complaint, pain score"));
    }
}
