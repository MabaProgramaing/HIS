using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Letters;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Letters.Commands.GenerateLetter;

public sealed class GenerateLetterCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GenerateLetterCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(GenerateLetterCommand request, CancellationToken cancellationToken)
    {
        var template = await dbContext.LetterTemplates.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.TemplateId && t.IsActive, cancellationToken);

        if (template is null)
            return Result.Failure<Guid>(Error.Validation("Letter.InvalidTemplate", "The specified letter template does not exist or is inactive."));

        var employeeData = await (
            from e in dbContext.Employees.AsNoTracking()
            where e.Id == request.EmployeeId
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            join f in dbContext.Facilities.AsNoTracking() on p.FacilityId equals f.Id
            join o in dbContext.Organizations.AsNoTracking() on f.OrganizationId equals o.Id
            select new
            {
                e.Id,
                e.EmployeeNumber,
                e.Name.FirstName,
                e.Name.MiddleName,
                e.Name.LastName,
                e.ArabicFullName,
                e.NationalId,
                e.Nationality,
                Gender = e.Gender.ToString(),
                e.HireDate,
                JobTitle = j.Name,
                PositionCode = p.Code,
                Department = u.Name,
                FacilityName = f.Name,
                OrganizationName = o.Name
            }).FirstOrDefaultAsync(cancellationToken);

        if (employeeData is null)
            return Result.Failure<Guid>(Error.Validation("Letter.InvalidEmployee", "The specified employee does not exist."));

        var activeContract = await dbContext.EmploymentContracts.AsNoTracking()
            .Where(c => c.EmployeeId == request.EmployeeId && c.Status == ContractStatus.Active)
            .OrderByDescending(c => c.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        var fullName = employeeData.MiddleName == null
            ? $"{employeeData.FirstName} {employeeData.LastName}"
            : $"{employeeData.FirstName} {employeeData.MiddleName} {employeeData.LastName}";

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

        var values = new Dictionary<string, string>
        {
            ["EmployeeFullName"] = fullName,
            ["EmployeeArabicName"] = employeeData.ArabicFullName ?? string.Empty,
            ["EmployeeNumber"] = employeeData.EmployeeNumber,
            ["NationalId"] = employeeData.NationalId ?? string.Empty,
            ["Nationality"] = employeeData.Nationality ?? string.Empty,
            ["Gender"] = employeeData.Gender,
            ["JobTitle"] = employeeData.JobTitle,
            ["PositionCode"] = employeeData.PositionCode,
            ["Department"] = employeeData.Department,
            ["Facility"] = employeeData.FacilityName,
            ["OrganizationName"] = employeeData.OrganizationName,
            ["HireDate"] = employeeData.HireDate.ToString("yyyy-MM-dd"),
            ["TodayDate"] = today.ToString("yyyy-MM-dd"),
            ["BaseSalary"] = activeContract?.BaseSalary?.ToString("N2") ?? string.Empty,
            ["ContractType"] = activeContract?.ContractType.ToString() ?? string.Empty,
            ["ContractStartDate"] = activeContract?.StartDate.ToString("yyyy-MM-dd") ?? string.Empty,
            ["ContractEndDate"] = activeContract?.EndDate?.ToString("yyyy-MM-dd") ?? string.Empty
        };

        var renderedContent = GenerateLetterTemplateRenderer.Render(template.BodyTemplate, values);

        // Last 8 chars, not first -- a version-7 GUID's leading chars are a millisecond timestamp that stays
        // identical for ~65 seconds, which would collide for two letters generated moments apart.
        var letterNumber = $"LTR-{dateTimeProvider.UtcNow:yyyyMMdd}-{Guid.CreateVersion7().ToString()[^8..]}".ToUpperInvariant();
        var generatedBy = currentUser.Username ?? "system";

        var letter = GeneratedLetter.Create(letterNumber, template.Id, request.EmployeeId, renderedContent, generatedBy);

        var repository = unitOfWork.Repository<GeneratedLetter>();
        await repository.AddAsync(letter, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(letter.Id);
    }
}
