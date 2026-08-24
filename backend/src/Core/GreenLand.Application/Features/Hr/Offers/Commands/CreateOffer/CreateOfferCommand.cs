using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Offers.Commands.CreateOffer;

public sealed record CreateOfferCommand(
    Guid ApplicationId,
    Guid PositionId,
    ContractType ContractType,
    decimal Salary,
    decimal? AllowancesTotal,
    string? BenefitsSummary,
    DateOnly JoiningDate,
    int? ProbationMonths,
    string? Conditions,
    DateOnly? ExpiryDate) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:offers:write";
}
