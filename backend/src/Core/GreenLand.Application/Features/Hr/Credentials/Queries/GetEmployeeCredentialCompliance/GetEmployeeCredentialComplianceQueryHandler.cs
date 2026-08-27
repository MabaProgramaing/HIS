using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Application.Features.Hr.Credentials.Queries.GetJobCredentialRequirements;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Credentials.Queries.GetEmployeeCredentialCompliance;

/// <summary>
/// Resolves the employee's current Job (via their current Position), asks
/// <see cref="GetJobCredentialRequirementsQueryHandler"/> what that job requires, then cross-references the
/// employee's actual <see cref="Credential"/> rows (their current version only) to report, per required
/// category, whether they currently hold a Verified/Expiring one that hasn't lapsed, or a gap
/// (Missing/Expired). No requirements configured for the job is a clean, fully-compliant empty report, not
/// an error -- see the class doc on <see cref="GetJobCredentialRequirementsQueryHandler"/>.
/// </summary>
public sealed class GetEmployeeCredentialComplianceQueryHandler(
    IApplicationDbContext dbContext, IBusinessRuleEvaluationService businessRuleEvaluationService, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetEmployeeCredentialComplianceQuery, Result<EmployeeCredentialComplianceDto>>
{
    public async Task<Result<EmployeeCredentialComplianceDto>> Handle(GetEmployeeCredentialComplianceQuery request, CancellationToken cancellationToken)
    {
        var employee = await (
            from e in dbContext.Employees.AsNoTracking()
            where e.Id == request.EmployeeId
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id
            select new { Employee = e, JobId = j.Id, JobCode = j.Code })
            .FirstOrDefaultAsync(cancellationToken);

        if (employee is null)
            return Result.Failure<EmployeeCredentialComplianceDto>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var requirementsHandler = new GetJobCredentialRequirementsQueryHandler(dbContext, businessRuleEvaluationService, dateTimeProvider);
        var requirementsResult = await requirementsHandler.Handle(new GetJobCredentialRequirementsQuery(employee.JobId), cancellationToken);

        if (requirementsResult.IsFailure)
            return Result.Failure<EmployeeCredentialComplianceDto>(requirementsResult.FirstError);

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var heldCredentials = await dbContext.Credentials.AsNoTracking()
            .Where(c => c.EmployeeId == request.EmployeeId && c.IsCurrentVersion)
            .Select(c => new { c.Category, c.Status, c.ExpiryDate })
            .ToListAsync(cancellationToken);

        var items = new List<CredentialComplianceItemDto>();

        foreach (var requirement in requirementsResult.Value)
        {
            if (!Enum.TryParse<CredentialCategory>(requirement.CredentialCategory, ignoreCase: true, out var category))
                continue;

            var candidates = heldCredentials.Where(c => c.Category == category).ToList();

            var validCredential = candidates.FirstOrDefault(c =>
                c.Status is CredentialVerificationStatus.Verified or CredentialVerificationStatus.Expiring
                && (c.ExpiryDate is null || c.ExpiryDate >= today));

            if (validCredential is not null)
            {
                items.Add(new CredentialComplianceItemDto(requirement.CredentialCategory, true, null, validCredential.ExpiryDate));
                continue;
            }

            var lapsedCredential = candidates
                .Where(c => c.ExpiryDate is not null && c.ExpiryDate < today)
                .OrderByDescending(c => c.ExpiryDate)
                .FirstOrDefault();

            items.Add(lapsedCredential is not null
                ? new CredentialComplianceItemDto(requirement.CredentialCategory, false, "Expired", lapsedCredential.ExpiryDate)
                : new CredentialComplianceItemDto(requirement.CredentialCategory, false, "Missing", null));
        }

        var employeeName = employee.Employee.Name.FirstName + " " + employee.Employee.Name.LastName;

        return Result.Success(new EmployeeCredentialComplianceDto(request.EmployeeId, employeeName, employee.JobCode, items));
    }
}
