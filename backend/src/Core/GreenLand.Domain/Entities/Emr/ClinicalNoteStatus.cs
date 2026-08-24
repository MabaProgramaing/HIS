namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Once a note leaves Draft, its NoteText/StructuredDataJson become immutable -- the only way its
/// displayed content changes afterward is through an additive ClinicalNoteAmendment child row
/// (spec §23 "never silently rewrite signed documentation").
/// </summary>
public enum ClinicalNoteStatus
{
    Draft = 1,
    Completed = 2,
    Signed = 3,
    Cosigned = 4,
    Amended = 5,
    Corrected = 6,
    EnteredInError = 7,
}
