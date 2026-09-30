using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// What a clean-room reading measured (spec §34). One row per parameter rather than a wide row of
/// nullable columns, because a work area monitors what its classification requires and an ante-room
/// that has no particle counter should have no particle reading, not a null one.
/// </summary>
public enum EnvironmentalParameter
{
    TemperatureCelsius = 1,

    RelativeHumidityPercent = 2,

    /// <summary>Differential pressure against the adjacent area, in pascals. Negative is a containment room.</summary>
    DifferentialPressurePascals = 3,

    /// <summary>Particles ≥ 0.5 µm per cubic metre — the ISO 14644 count that classifies the room.</summary>
    ParticleCount05Micron = 4,

    /// <summary>Particles ≥ 5.0 µm per cubic metre.</summary>
    ParticleCount5Micron = 5,

    /// <summary>Air changes per hour.</summary>
    AirChangesPerHour = 6,
}

/// <summary>Where a reading was taken and what it is allowed to be.</summary>
public sealed class CleanRoomWorkArea : AuditableEntity
{
    public Guid PharmacyLocationId { get; private set; }

    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    /// <summary>The ISO 14644 class this area is qualified to, as a number: 5 for a laminar-flow hood, 7 for the room around it.</summary>
    public int? IsoClass { get; private set; }

    /// <summary>
    /// How long a reading stays good for (spec §34). A sterile batch may only be released when a
    /// within-limits reading covers the moment it was compounded, and this is the window that
    /// "covers" means. Per area because a hood is monitored continuously and an ante-room is not.
    /// </summary>
    public int ReadingValidityMinutes { get; private set; }

    /// <summary>
    /// Whether a missing or stale reading stops a release. False leaves an area exactly as it behaved
    /// before monitoring existed — which is what every area starts as, so switching this on is a
    /// facility's deliberate act rather than something that silently stops the IV room one morning.
    /// </summary>
    public bool BlocksReleaseWithoutReading { get; private set; }

    public bool IsActive { get; private set; }

    private readonly List<EnvironmentalLimit> _limits = [];

    public IReadOnlyCollection<EnvironmentalLimit> Limits => _limits.AsReadOnly();

    private CleanRoomWorkArea()
    {
    }

    public static CleanRoomWorkArea Create(
        Guid pharmacyLocationId,
        string code,
        string nameEn,
        string? nameAr = null,
        int? isoClass = null,
        int readingValidityMinutes = 720,
        bool blocksReleaseWithoutReading = false)
    {
        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("A work area belongs to a pharmacy location.", nameof(pharmacyLocationId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("A work area code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("A work area name is required.", nameof(nameEn));

        if (readingValidityMinutes is < 1 or > 10080)
            throw new ArgumentOutOfRangeException(nameof(readingValidityMinutes), "A reading is good for between a minute and a week.");

        if (isoClass is < 1 or > 9)
            throw new ArgumentOutOfRangeException(nameof(isoClass), "ISO 14644 classes run from 1 to 9.");

        return new CleanRoomWorkArea
        {
            PharmacyLocationId = pharmacyLocationId,
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim(),
            IsoClass = isoClass,
            ReadingValidityMinutes = readingValidityMinutes,
            BlocksReleaseWithoutReading = blocksReleaseWithoutReading,
            IsActive = true,
        };
    }

    public EnvironmentalLimit SetLimit(EnvironmentalParameter parameter, decimal? minimum, decimal? maximum)
    {
        if (minimum is null && maximum is null)
            throw new ArgumentException("A limit with neither a floor nor a ceiling is not a limit.", nameof(minimum));

        if (minimum is { } low && maximum is { } high && low > high)
            throw new ArgumentException("A limit's minimum cannot exceed its maximum.", nameof(minimum));

        var existing = _limits.FirstOrDefault(l => l.Parameter == parameter);

        if (existing is not null)
        {
            existing.Update(minimum, maximum);
            return existing;
        }

        var limit = EnvironmentalLimit.Create(Id, parameter, minimum, maximum);
        _limits.Add(limit);

        return limit;
    }

    public void Reconfigure(
        string nameEn,
        string? nameAr,
        int? isoClass,
        int readingValidityMinutes,
        bool blocksReleaseWithoutReading,
        bool isActive)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("A work area name is required.", nameof(nameEn));

        if (readingValidityMinutes is < 1 or > 10080)
            throw new ArgumentOutOfRangeException(nameof(readingValidityMinutes), "A reading is good for between a minute and a week.");

        if (isoClass is < 1 or > 9)
            throw new ArgumentOutOfRangeException(nameof(isoClass), "ISO 14644 classes run from 1 to 9.");

        NameEn = nameEn.Trim();
        NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim();
        IsoClass = isoClass;
        ReadingValidityMinutes = readingValidityMinutes;
        BlocksReleaseWithoutReading = blocksReleaseWithoutReading;
        IsActive = isActive;
    }

    public void Deactivate() => IsActive = false;
}

/// <summary>One parameter's allowed range for a work area.</summary>
public sealed class EnvironmentalLimit : AuditableEntity
{
    public Guid CleanRoomWorkAreaId { get; private set; }

    public EnvironmentalParameter Parameter { get; private set; }

    public decimal? Minimum { get; private set; }

    public decimal? Maximum { get; private set; }

    private EnvironmentalLimit()
    {
    }

    public static EnvironmentalLimit Create(Guid workAreaId, EnvironmentalParameter parameter, decimal? minimum, decimal? maximum) =>
        new()
        {
            CleanRoomWorkAreaId = workAreaId,
            Parameter = parameter,
            Minimum = minimum,
            Maximum = maximum,
        };

    internal void Update(decimal? minimum, decimal? maximum)
    {
        Minimum = minimum;
        Maximum = maximum;
    }

    /// <summary>True when the value falls outside this limit. A limit open at one end only bounds the other.</summary>
    public bool IsBreachedBy(decimal value) =>
        (Minimum is { } low && value < low) || (Maximum is { } high && value > high);
}

/// <summary>
/// A set of readings taken in one work area at one moment (spec §34).
///
/// <para>
/// Grouped rather than one row per parameter because a reading is an event — somebody stood in the
/// room at 07:15 and wrote down what the gauges said — and a release asks "was the room in
/// specification when this batch was made", which is a question about the whole set.
/// </para>
/// </summary>
public sealed class EnvironmentalReading : AuditableEntity
{
    public Guid CleanRoomWorkAreaId { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public Guid RecordedByUserId { get; private set; }

    /// <summary>True when every measured value sat inside its limit. Computed at recording and stored, because a limit that changes later must not rewrite history.</summary>
    public bool IsWithinLimits { get; private set; }

    public string? Notes { get; private set; }

    private readonly List<EnvironmentalReadingValue> _values = [];

    public IReadOnlyCollection<EnvironmentalReadingValue> Values => _values.AsReadOnly();

    private EnvironmentalReading()
    {
    }

    public static EnvironmentalReading Record(
        CleanRoomWorkArea workArea,
        IReadOnlyCollection<(EnvironmentalParameter Parameter, decimal Value)> values,
        Guid recordedByUserId,
        DateTimeOffset recordedAt,
        string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(workArea);

        if (values.Count == 0)
            throw new ArgumentException("A reading with no values is not a reading.", nameof(values));

        if (recordedByUserId == Guid.Empty)
            throw new ArgumentException("Somebody took the reading.", nameof(recordedByUserId));

        var reading = new EnvironmentalReading
        {
            CleanRoomWorkAreaId = workArea.Id,
            RecordedAt = recordedAt,
            RecordedByUserId = recordedByUserId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        var within = true;

        foreach (var (parameter, value) in values)
        {
            var limit = workArea.Limits.FirstOrDefault(l => l.Parameter == parameter);

            // A parameter with no limit is recorded and does not judge: the room may monitor
            // something it has not been given a specification for, and inventing one here would be
            // worse than reporting the number.
            var breached = limit?.IsBreachedBy(value) ?? false;

            if (breached)
                within = false;

            reading._values.Add(EnvironmentalReadingValue.Create(reading.Id, parameter, value, breached));
        }

        reading.IsWithinLimits = within;

        return reading;
    }

    /// <summary>True when this reading still covers <paramref name="asOf"/> under the area's validity window.</summary>
    public bool Covers(DateTimeOffset asOf, int validityMinutes) =>
        RecordedAt <= asOf && asOf <= RecordedAt.AddMinutes(validityMinutes);
}

/// <summary>One gauge's number, and whether it was outside its limit when it was written down.</summary>
public sealed class EnvironmentalReadingValue : AuditableEntity
{
    public Guid EnvironmentalReadingId { get; private set; }

    public EnvironmentalParameter Parameter { get; private set; }

    public decimal Value { get; private set; }

    public bool IsBreach { get; private set; }

    private EnvironmentalReadingValue()
    {
    }

    public static EnvironmentalReadingValue Create(Guid readingId, EnvironmentalParameter parameter, decimal value, bool isBreach) =>
        new()
        {
            EnvironmentalReadingId = readingId,
            Parameter = parameter,
            Value = value,
            IsBreach = isBreach,
        };
}

/// <summary>
/// What a pharmacist decided about the preparations an excursion covered (spec §34).
///
/// <para>
/// Mirrors <see cref="ColdChainDecision"/> deliberately, minus <c>Destroyed</c>: destroying a batch
/// is already its own command against one preparation and carries its own judgement, and a
/// sweep-wide destroy would be a blunt instrument applied to work somebody may still be able to
/// salvage. Quarantine holds them; destruction stays a decision per batch.
/// </para>
/// </summary>
public enum EnvironmentalExcursionDecision
{
    Pending = 1,

    Released = 2,

    Quarantined = 3,
}

/// <summary>
/// A period in which a work area was out of specification, and what was made in it while it was
/// (spec §34).
///
/// <para>
/// <b>The window starts at the last good reading, not at the bad one.</b> All the room can tell us is
/// that it was in specification at 07:15 and out of it at 13:40; everything compounded in between was
/// made in an environment nobody can vouch for. Starting the window at the breach would sweep only
/// what came after the alarm and quietly release the hours that are actually in question.
/// </para>
/// </summary>
public sealed class EnvironmentalExcursion : AuditableEntity
{
    public Guid CleanRoomWorkAreaId { get; private set; }

    public string ExcursionNumber { get; private set; } = null!;

    /// <summary>The reading whose values were out of limits.</summary>
    public Guid DetectedByReadingId { get; private set; }

    /// <summary>The last moment the area was known to be in specification. See the class remarks.</summary>
    public DateTimeOffset StartedAt { get; private set; }

    /// <summary>Null while the area has not yet given a within-limits reading.</summary>
    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>The reading that closed it.</summary>
    public Guid? ResolvedByReadingId { get; private set; }

    public EnvironmentalExcursionDecision Decision { get; private set; }

    public Guid? DecidedByUserId { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public string? DecisionNotes { get; private set; }

    private readonly List<EnvironmentalExcursionPreparation> _preparations = [];

    public IReadOnlyCollection<EnvironmentalExcursionPreparation> Preparations => _preparations.AsReadOnly();

    public bool IsOpen => EndedAt is null;

    public bool IsPending => Decision is EnvironmentalExcursionDecision.Pending;

    private EnvironmentalExcursion()
    {
    }

    public static EnvironmentalExcursion Open(
        Guid cleanRoomWorkAreaId,
        string excursionNumber,
        Guid detectedByReadingId,
        DateTimeOffset startedAt)
    {
        if (cleanRoomWorkAreaId == Guid.Empty)
            throw new ArgumentException("An excursion belongs to a work area.", nameof(cleanRoomWorkAreaId));

        if (string.IsNullOrWhiteSpace(excursionNumber))
            throw new ArgumentException("An excursion number is required.", nameof(excursionNumber));

        return new EnvironmentalExcursion
        {
            CleanRoomWorkAreaId = cleanRoomWorkAreaId,
            ExcursionNumber = excursionNumber.Trim(),
            DetectedByReadingId = detectedByReadingId,
            StartedAt = startedAt,
            Decision = EnvironmentalExcursionDecision.Pending,
        };
    }

    public void Close(Guid resolvedByReadingId, DateTimeOffset endedAt)
    {
        if (!IsOpen)
            throw new InvalidOperationException("That excursion is already closed.");

        if (endedAt < StartedAt)
            throw new ArgumentException("An excursion cannot end before it started.", nameof(endedAt));

        EndedAt = endedAt;
        ResolvedByReadingId = resolvedByReadingId;
    }

    /// <summary>
    /// Attaches a preparation made while the area was out of specification. Idempotent, because the
    /// sweep runs again when the excursion closes: a batch compounded after the alarm and before the
    /// room came back is exactly the case a one-shot sweep at opening time would miss.
    /// </summary>
    public EnvironmentalExcursionPreparation? Sweep(Guid preparationId, string batchNumber, PreparationStatus statusAtSweep)
    {
        if (_preparations.Any(p => p.CompoundedPreparationId == preparationId))
            return null;

        var swept = EnvironmentalExcursionPreparation.Create(Id, preparationId, batchNumber, statusAtSweep);
        _preparations.Add(swept);

        return swept;
    }

    public void Decide(EnvironmentalExcursionDecision decision, Guid decidedByUserId, DateTimeOffset decidedAt, string? notes)
    {
        if (decision is EnvironmentalExcursionDecision.Pending)
            throw new ArgumentException("'Pending' is where an excursion starts, not a decision.", nameof(decision));

        if (!IsPending)
            throw new InvalidOperationException($"That excursion was already decided as '{Decision}'.");

        if (decidedByUserId == Guid.Empty)
            throw new ArgumentException("A decision must be attributed.", nameof(decidedByUserId));

        if (decision is EnvironmentalExcursionDecision.Quarantined && string.IsNullOrWhiteSpace(notes))
            throw new ArgumentException("Holding a batch needs the assessment that justifies it.", nameof(notes));

        Decision = decision;
        DecidedByUserId = decidedByUserId;
        DecidedAt = decidedAt;
        DecisionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }
}

/// <summary>One preparation an excursion covered, and what had already happened to it.</summary>
public sealed class EnvironmentalExcursionPreparation : AuditableEntity
{
    public Guid EnvironmentalExcursionId { get; private set; }

    public Guid CompoundedPreparationId { get; private set; }

    /// <summary>Copied so the sweep list stays readable without joining, exactly as the cold-chain lot rows do.</summary>
    public string BatchNumber { get; private set; } = null!;

    /// <summary>
    /// What the preparation's status was when the sweep found it. A batch already released and given
    /// to a patient is a different conversation from one still awaiting its check, and the decision
    /// screen must be able to tell them apart.
    /// </summary>
    public PreparationStatus StatusAtSweep { get; private set; }

    /// <summary>True once the decision actually moved this preparation to quarantine.</summary>
    public bool WasQuarantined { get; private set; }

    private EnvironmentalExcursionPreparation()
    {
    }

    public static EnvironmentalExcursionPreparation Create(
        Guid excursionId, Guid preparationId, string batchNumber, PreparationStatus statusAtSweep) =>
        new()
        {
            EnvironmentalExcursionId = excursionId,
            CompoundedPreparationId = preparationId,
            BatchNumber = batchNumber,
            StatusAtSweep = statusAtSweep,
        };

    public void MarkQuarantined() => WasQuarantined = true;
}
