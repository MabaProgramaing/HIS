using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One follow-up lab test scheduled/recorded against an <see cref="ExposureIncident"/> (spec §84's "Testing"). <see cref="TestType"/> is free text (e.g. "HIV Baseline", "HBsAb 6-week") since the panel varies by exposure type and local protocol.</summary>
public sealed class ExposureFollowUpTest : AuditableEntity
{
    public Guid ExposureIncidentId { get; private set; }

    public string TestType { get; private set; } = null!;

    public DateOnly TestDate { get; private set; }

    public string? Result { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    private ExposureFollowUpTest()
    {
    }

    public static ExposureFollowUpTest Create(Guid exposureIncidentId, string testType, DateOnly testDate, string? notes, DateTimeOffset recordedAt)
    {
        if (exposureIncidentId == Guid.Empty)
            throw new ArgumentException("Exposure incident is required.", nameof(exposureIncidentId));

        if (string.IsNullOrWhiteSpace(testType))
            throw new ArgumentException("Test type is required.", nameof(testType));

        return new ExposureFollowUpTest
        {
            ExposureIncidentId = exposureIncidentId,
            TestType = testType.Trim(),
            TestDate = testDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            RecordedAt = recordedAt
        };
    }

    public void RecordResult(string result)
    {
        if (Result is not null)
            throw new InvalidOperationException("A result has already been recorded for this test.");

        if (string.IsNullOrWhiteSpace(result))
            throw new ArgumentException("Result is required.", nameof(result));

        Result = result.Trim();
    }

    /// <summary>A test awaiting its result -- used by <see cref="ExposureIncident.Close"/>'s precheck.</summary>
    public bool IsPending => Result is null;
}
