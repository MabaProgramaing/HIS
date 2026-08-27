using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Bed within a room (spec §8). Occupancy is driven by admission/transfer/discharge, never set directly by a form.</summary>
public sealed class Bed : AuditableEntity
{
    public Guid RoomId { get; private set; }

    public string Code { get; private set; } = null!;

    public BedStatus Status { get; private set; }

    public bool IsActive { get; private set; }

    private Bed()
    {
    }

    public static Bed Create(Guid roomId, string code)
    {
        if (roomId == Guid.Empty)
            throw new ArgumentException("Room is required.", nameof(roomId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        return new Bed
        {
            RoomId = roomId,
            Code = code.Trim().ToUpperInvariant(),
            Status = BedStatus.Available,
            IsActive = true,
        };
    }

    public void Occupy()
    {
        if (Status != BedStatus.Available)
            throw new InvalidOperationException($"A bed in status '{Status}' cannot be occupied.");

        Status = BedStatus.Occupied;
    }

    public void Release()
    {
        if (Status == BedStatus.Occupied)
            Status = BedStatus.Available;
    }

    public void MarkOutOfService()
    {
        if (Status == BedStatus.Occupied)
            throw new InvalidOperationException("An occupied bed cannot be taken out of service.");

        Status = BedStatus.OutOfService;
    }

    public void ReturnToService()
    {
        if (Status == BedStatus.OutOfService)
            Status = BedStatus.Available;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
