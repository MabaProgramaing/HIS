namespace GreenLand.Application.Features.Hr.PromotionsTransfers.DTOs;

public sealed record PromoteEmployeeResultDto(
    Guid EmployeeId,
    Guid NewPositionId,
    Guid NewContractId,
    Guid? CompensationChangeRequestId);
