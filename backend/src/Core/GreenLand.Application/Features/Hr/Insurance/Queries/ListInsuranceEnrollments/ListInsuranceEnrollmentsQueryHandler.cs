using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Insurance.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Insurance.Queries.ListInsuranceEnrollments;

/// <summary>Assembles each enrollment's covered-dependent names as a separate in-memory pass after paging
/// -- a per-row grouped sub-collection does not translate reliably to SQL alongside a Skip/Take page, the
/// same reasoning already applied elsewhere in this build for query shapes EF Core can't project directly.</summary>
public sealed class ListInsuranceEnrollmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListInsuranceEnrollmentsQuery, Result<PagedResult<InsuranceEnrollmentDto>>>
{
    public async Task<Result<PagedResult<InsuranceEnrollmentDto>>> Handle(ListInsuranceEnrollmentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.InsuranceEnrollments.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(e => e.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(e => e.Status == request.Status);

        var joined =
            from en in query
            join e in dbContext.Employees.AsNoTracking() on en.EmployeeId equals e.Id
            join p in dbContext.InsurancePlans.AsNoTracking() on en.InsurancePlanId equals p.Id
            join pr in dbContext.InsuranceProviders.AsNoTracking() on p.InsuranceProviderId equals pr.Id
            orderby en.CreatedAt descending, en.Id
            select new { en, e, p, pr };

        var totalCount = await joined.CountAsync(cancellationToken);

        var page = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var enrollmentIds = page.Select(x => x.en.Id).ToList();

        var dependentNamesByEnrollment = await (
            from link in dbContext.InsuranceEnrollmentDependents.AsNoTracking()
            where enrollmentIds.Contains(link.InsuranceEnrollmentId)
            join d in dbContext.EmployeeDependents.AsNoTracking() on link.EmployeeDependentId equals d.Id
            select new { link.InsuranceEnrollmentId, d.FullName })
            .ToListAsync(cancellationToken);

        var items = page.Select(x => new InsuranceEnrollmentDto(
            x.en.Id, x.en.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.en.InsurancePlanId, x.p.Name, x.pr.Name,
            x.p.CoverageType.ToString(), x.en.StartDate, x.en.EndDate, x.en.EmployeeContribution, x.en.EmployerContribution,
            x.en.CardNumber, x.en.Status.ToString(), x.en.ApprovedBy, x.en.ApprovedAt, x.en.RejectionReason, x.en.TerminationReason,
            dependentNamesByEnrollment.Where(d => d.InsuranceEnrollmentId == x.en.Id).Select(d => d.FullName).ToList(),
            x.en.CreatedAt))
            .ToList();

        return Result.Success(new PagedResult<InsuranceEnrollmentDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
