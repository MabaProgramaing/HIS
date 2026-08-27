using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class ClinicalNoteTemplateTests
{
    [Fact]
    public void Create_SetsIsActiveTrue()
    {
        var template = ClinicalNoteTemplate.Create("Cardiology SOAP Note", ClinicalNoteType.SOAPNote, requiresCosignature: true);

        Assert.True(template.IsActive);
        Assert.True(template.RequiresCosignature);
    }

    [Fact]
    public void Create_WithEmptyName_Throws()
    {
        Assert.Throws<ArgumentException>(() => ClinicalNoteTemplate.Create("", ClinicalNoteType.SOAPNote, false));
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var template = ClinicalNoteTemplate.Create("Progress Note", ClinicalNoteType.ProgressNote, false);

        template.Deactivate();

        Assert.False(template.IsActive);
    }
}
