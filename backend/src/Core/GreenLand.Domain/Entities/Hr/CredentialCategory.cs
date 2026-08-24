namespace GreenLand.Domain.Entities.Hr;

/// <summary>Credential categories (spec §21). Professional License/Registration/Board Certification/etc. all share one <see cref="Credential"/> shape rather than separate tables per category.</summary>
public enum CredentialCategory
{
    ProfessionalLicense = 1,
    ProfessionalRegistration = 2,
    UniversityDegree = 3,
    BoardCertification = 4,
    Residency = 5,
    Fellowship = 6,
    Specialty = 7,
    Subspecialty = 8,
    Bls = 9,
    Acls = 10,
    Pals = 11,
    Atls = 12,
    ProfessionalMembership = 13,
    Other = 14
}
