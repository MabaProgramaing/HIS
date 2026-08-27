using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.StartOffboardingClearance;

/// <summary>
/// Creates the real <see cref="OffboardingClearance"/> child rows for this case (spec §98) -- always the six
/// core areas, plus Pharmacy/Laboratory/Library only when the employee's current <see cref="Position"/>'s
/// <see cref="OrgUnit"/> name or <see cref="Job"/> name/category text-matches the area (a case-insensitive
/// substring check), the one real "if relevant" signal this build has (no structured department-category
/// field exists anywhere) -- see <see cref="OffboardingClearanceArea"/>'s doc-comment.
/// </summary>
public sealed class StartOffboardingClearanceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<StartOffboardingClearanceCommand, Result>
{
    private static readonly (string Keyword, OffboardingClearanceArea Area)[] ConditionalAreas =
    [
        ("pharmac", OffboardingClearanceArea.PharmacyClearance),
        ("laborator", OffboardingClearanceArea.LaboratoryClearance),
        ("librar", OffboardingClearanceArea.LibraryClearance)
    ];

    public async Task<Result> Handle(StartOffboardingClearanceCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OffboardingCase>();
        var offboardingCase = await repository.GetByIdAsync(request.CaseId, cancellationToken);

        if (offboardingCase is null)
            return Result.Failure(Error.NotFound("OffboardingCase.NotFound", $"Offboarding case '{request.CaseId}' was not found."));

        if (offboardingCase.Status != OffboardingCaseStatus.HrReviewed)
            return Result.Failure(Error.Conflict("OffboardingCase.NotHrReviewed", "Only an HR-reviewed case can start clearance."));

        var employee = await dbContext.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == offboardingCase.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{offboardingCase.EmployeeId}' was not found."));

        offboardingCase.StartClearance();
        repository.Update(offboardingCase);

        var clearanceRepository = unitOfWork.Repository<OffboardingClearance>();

        OffboardingClearanceArea[] coreAreas =
        [
            OffboardingClearanceArea.AssetReturn,
            OffboardingClearanceArea.AccessRevocation,
            OffboardingClearanceArea.FinanceClearance,
            OffboardingClearanceArea.DepartmentClearance,
            OffboardingClearanceArea.LoanSettlement,
            OffboardingClearanceArea.LeaveSettlement
        ];

        foreach (var area in coreAreas)
            await clearanceRepository.AddAsync(OffboardingClearance.Create(offboardingCase.Id, area), cancellationToken);

        var relevanceText = await (
            from p in dbContext.Positions.AsNoTracking()
            where p.Id == employee.CurrentPositionId
            join ou in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals ou.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id
            select ou.Name + " " + j.Name + " " + (j.JobCategory ?? string.Empty))
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        foreach (var (keyword, area) in ConditionalAreas)
        {
            if (relevanceText.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                await clearanceRepository.AddAsync(OffboardingClearance.Create(offboardingCase.Id, area), cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
