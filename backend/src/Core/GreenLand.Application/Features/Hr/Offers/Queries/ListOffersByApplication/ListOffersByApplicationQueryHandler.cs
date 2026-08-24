using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offers.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offers.Queries.ListOffersByApplication;

public sealed class ListOffersByApplicationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOffersByApplicationQuery, Result<List<OfferDto>>>
{
    public async Task<Result<List<OfferDto>>> Handle(ListOffersByApplicationQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from o in dbContext.Offers.AsNoTracking()
            where o.ApplicationId == request.ApplicationId
            join p in dbContext.Positions.AsNoTracking() on o.PositionId equals p.Id
            join ab in dbContext.Employees.AsNoTracking() on o.ApprovedByEmployeeId equals ab.Id into abGroup
            from ab in abGroup.DefaultIfEmpty()
            orderby o.Version descending
            select new OfferDto(
                o.Id, o.OfferNumber, o.ApplicationId, o.Version, o.SupersedesOfferId, o.PositionId, p.Code, o.ContractType.ToString(),
                o.Salary, o.AllowancesTotal, o.BenefitsSummary, o.JoiningDate, o.ProbationMonths, o.Conditions, o.ExpiryDate,
                o.Status.ToString(), o.ApprovedByEmployeeId, ab == null ? null : ab.Name.FirstName + " " + ab.Name.LastName,
                o.ApprovedAt, o.SentAt, o.RespondedAt, o.CandidateSignedAt, o.DeclineReason, o.WithdrawReason, o.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
