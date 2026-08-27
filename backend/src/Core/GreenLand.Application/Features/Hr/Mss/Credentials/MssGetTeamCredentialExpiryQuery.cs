using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Credentials.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.Credentials;

public sealed record MssGetTeamCredentialExpiryQuery(int DaysAhead = 90) : IQuery<Result<List<CredentialDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssGetTeamCredentialExpiryQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MssGetTeamCredentialExpiryQuery, Result<List<CredentialDto>>>
{
    public async Task<Result<List<CredentialDto>>> Handle(MssGetTeamCredentialExpiryQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<List<CredentialDto>>(teamResult.FirstError);

        var teamIds = teamResult.Value.DirectReportEmployeeIds;

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var horizon = today.AddDays(request.DaysAhead);

        var items = await (
            from c in dbContext.Credentials.AsNoTracking()
            where teamIds.Contains(c.EmployeeId) && c.IsCurrentVersion
                && (c.Status == CredentialVerificationStatus.Verified || c.Status == CredentialVerificationStatus.Expiring)
                && c.ExpiryDate != null && c.ExpiryDate >= today && c.ExpiryDate <= horizon
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            orderby c.ExpiryDate
            select new CredentialDto(
                c.Id, c.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, e.EmployeeNumber, c.Category.ToString(),
                c.CredentialNumber, c.IssuingAuthority, c.IssuingCountry, c.IssueDate, c.ExpiryDate, c.Status.ToString(),
                c.VerifiedBy, c.VerificationDate, c.VerificationMethod, c.VerificationSource, c.IsPrimarySourceVerified,
                c.Notes, c.Restrictions, c.Version, c.SupersedesCredentialId, c.IsCurrentVersion, c.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
