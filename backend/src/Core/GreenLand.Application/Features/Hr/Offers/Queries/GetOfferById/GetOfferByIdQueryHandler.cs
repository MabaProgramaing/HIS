using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offers.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offers.Queries.GetOfferById;

public sealed class GetOfferByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOfferByIdQuery, Result<OfferDto>>
{
    public async Task<Result<OfferDto>> Handle(GetOfferByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from o in dbContext.Offers.AsNoTracking()
            where o.Id == request.Id
            join p in dbContext.Positions.AsNoTracking() on o.PositionId equals p.Id
            join ab in dbContext.Employees.AsNoTracking() on o.ApprovedByEmployeeId equals ab.Id into abGroup
            from ab in abGroup.DefaultIfEmpty()
            select new OfferDto(
                o.Id, o.OfferNumber, o.ApplicationId, o.Version, o.SupersedesOfferId, o.PositionId, p.Code, o.ContractType.ToString(),
                o.Salary, o.AllowancesTotal, o.BenefitsSummary, o.JoiningDate, o.ProbationMonths, o.Conditions, o.ExpiryDate,
                o.Status.ToString(), o.ApprovedByEmployeeId, ab == null ? null : ab.Name.FirstName + " " + ab.Name.LastName,
                o.ApprovedAt, o.SentAt, o.RespondedAt, o.CandidateSignedAt, o.DeclineReason, o.WithdrawReason, o.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<OfferDto>(Error.NotFound("Offer.NotFound", $"Offer '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
