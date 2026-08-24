using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Credentials.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Credentials.Queries.GetCredentialById;

public sealed class GetCredentialByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCredentialByIdQuery, Result<CredentialDetailDto>>
{
    public async Task<Result<CredentialDetailDto>> Handle(GetCredentialByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from c in dbContext.Credentials.AsNoTracking()
            where c.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            select new CredentialDto(
                c.Id, c.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, e.EmployeeNumber, c.Category.ToString(),
                c.CredentialNumber, c.IssuingAuthority, c.IssuingCountry, c.IssueDate, c.ExpiryDate, c.Status.ToString(),
                c.VerifiedBy, c.VerificationDate, c.VerificationMethod, c.VerificationSource, c.IsPrimarySourceVerified,
                c.Notes, c.Restrictions, c.Version, c.SupersedesCredentialId, c.IsCurrentVersion, c.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        if (dto is null)
            return Result.Failure<CredentialDetailDto>(Error.NotFound("Credential.NotFound", $"Credential '{request.Id}' was not found."));

        var history = await dbContext.CredentialVerifications.AsNoTracking()
            .Where(v => v.CredentialId == request.Id)
            .OrderBy(v => v.RequestedAt)
            .Select(v => new CredentialVerificationDto(
                v.Id, v.CredentialId, v.Status.ToString(), v.RequestedBy, v.RequestedAt, v.VerificationMethod, v.VerificationSource, v.EvidenceNotes, v.CompletedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new CredentialDetailDto(dto, history));
    }
}
