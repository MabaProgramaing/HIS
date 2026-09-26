using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.Documents;

/// <summary>
/// "Employee Documents according to authorization" (spec §91): a manager sees only Public/Internal
/// documents for their team, never Confidential/Restricted ones (national ID scans, disciplinary
/// records, etc.) -- that tier stays HR-only via the real <c>hr:documents:read</c> permission.
/// </summary>
public sealed record MssListTeamDocumentsQuery(int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<EmployeeDocumentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssListTeamDocumentsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssListTeamDocumentsQuery, Result<PagedResult<EmployeeDocumentDto>>>
{
    public async Task<Result<PagedResult<EmployeeDocumentDto>>> Handle(MssListTeamDocumentsQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<PagedResult<EmployeeDocumentDto>>(teamResult.FirstError);

        var teamIds = teamResult.Value.DirectReportEmployeeIds;

        var query = dbContext.EmployeeDocuments.AsNoTracking()
            .Where(d => teamIds.Contains(d.EmployeeId) && d.IsCurrentVersion
                && (d.ConfidentialityLevel == ConfidentialityLevel.Public || d.ConfidentialityLevel == ConfidentialityLevel.Internal));

        var joined =
            from d in query
            join e in dbContext.Employees.AsNoTracking() on d.EmployeeId equals e.Id
            orderby d.CreatedAt descending, d.Id
            select new { d, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var items = await joined
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new EmployeeDocumentDto(
                x.d.Id, x.d.EmployeeId,
                x.e.Name.MiddleName == null ? x.e.Name.FirstName + " " + x.e.Name.LastName : x.e.Name.FirstName + " " + x.e.Name.MiddleName + " " + x.e.Name.LastName,
                x.e.EmployeeNumber, x.d.DocumentType.ToString(), x.d.DocumentNumber, x.d.IssueDate, x.d.ExpiryDate, x.d.Issuer, x.d.Country,
                x.d.Version, x.d.SupersedesDocumentId, x.d.IsCurrentVersion, x.d.VerificationStatus.ToString(), x.d.VerifiedBy, x.d.VerifiedAt,
                x.d.VerificationNotes, x.d.ConfidentialityLevel.ToString(), x.d.FileName, x.d.ContentType, x.d.FileSizeBytes, x.d.Sha256Hash,
                x.d.RelatedEntityType, x.d.RelatedEntityId, x.d.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<EmployeeDocumentDto>(items, totalCount, pageNumber, pageSize));
    }
}
