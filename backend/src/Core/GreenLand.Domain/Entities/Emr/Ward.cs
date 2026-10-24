using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>What intensity of care a ward delivers (spec §45). Drives which boards a ward appears on.</summary>
public enum WardCareLevel
{
    General = 1,
    HighDependency = 2,
    IntensiveCare = 3,
}

/// <summary>Inpatient ward (spec §8). Deactivate, never delete (policy §35) — admissions and transfer history keep referencing it.</summary>
public sealed class Ward : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public WardCareLevel CareLevel { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>The nurse in charge this shift (see <see cref="TakeCharge"/>).</summary>
    public Guid? ChargeNurseId { get; private set; }

    public DateTimeOffset? ChargeNurseSince { get; private set; }

    private Ward()
    {
    }

    public static Ward Create(string code, string nameEn, string? nameAr = null, WardCareLevel careLevel = WardCareLevel.General)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("Name is required.", nameof(nameEn));

        return new Ward
        {
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim(),
            CareLevel = careLevel,
            IsActive = true,
        };
    }

    public void Update(string nameEn, string? nameAr, WardCareLevel? careLevel = null)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("Name is required.", nameof(nameEn));

        NameEn = nameEn.Trim();
        NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim();

        if (careLevel is { } level)
            CareLevel = level;
    }

    /// <summary>
    /// The nurse in charge of the ward this shift: whoever last took charge. Late ward work escalates to
    /// them; with nobody in charge it goes to everyone who may supervise nursing work.
    /// </summary>
    public void TakeCharge(Guid nurseId, DateTimeOffset at)
    {
        if (nurseId == Guid.Empty)
            throw new ArgumentException("A nurse is required.", nameof(nurseId));

        ChargeNurseId = nurseId;
        ChargeNurseSince = at;
    }

    public void ClearCharge()
    {
        ChargeNurseId = null;
        ChargeNurseSince = null;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
