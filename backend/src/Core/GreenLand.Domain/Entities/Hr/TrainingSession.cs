using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One scheduled instance of a <see cref="TrainingCourse"/> (spec §72) -- classroom, e-learning,
/// or external. <see cref="InstructorName"/>/<see cref="Location"/> are free text ("Trainers" per spec §72)
/// since no separate Trainer/Vendor catalog exists anywhere in this codebase to link to honestly.</summary>
public sealed class TrainingSession : AuditableEntity
{
    public Guid CourseId { get; private set; }

    public TrainingDeliveryMode DeliveryMode { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public string? Location { get; private set; }

    public string? InstructorName { get; private set; }

    public int? Capacity { get; private set; }

    public decimal? Cost { get; private set; }

    public TrainingSessionStatus Status { get; private set; }

    private TrainingSession()
    {
    }

    public static TrainingSession Create(
        Guid courseId, TrainingDeliveryMode deliveryMode, DateOnly startDate, DateOnly endDate,
        string? location, string? instructorName, int? capacity, decimal? cost)
    {
        if (courseId == Guid.Empty)
            throw new ArgumentException("Course is required.", nameof(courseId));

        if (endDate < startDate)
            throw new ArgumentException("End date cannot be before the start date.", nameof(endDate));

        if (capacity is <= 0)
            throw new ArgumentException("Capacity must be greater than 0 when set.", nameof(capacity));

        if (cost < 0)
            throw new ArgumentException("Cost cannot be negative.", nameof(cost));

        return new TrainingSession
        {
            CourseId = courseId,
            DeliveryMode = deliveryMode,
            StartDate = startDate,
            EndDate = endDate,
            Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim(),
            InstructorName = string.IsNullOrWhiteSpace(instructorName) ? null : instructorName.Trim(),
            Capacity = capacity,
            Cost = cost,
            Status = TrainingSessionStatus.Scheduled
        };
    }

    public void Complete()
    {
        if (Status != TrainingSessionStatus.Scheduled)
            throw new InvalidOperationException("Only a scheduled session can be completed.");

        Status = TrainingSessionStatus.Completed;
    }

    public void Cancel()
    {
        if (Status != TrainingSessionStatus.Scheduled)
            throw new InvalidOperationException("Only a scheduled session can be cancelled.");

        Status = TrainingSessionStatus.Cancelled;
    }
}
