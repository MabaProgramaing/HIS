using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offboarding.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offboarding.Queries.GetFinalSettlementPreview;

public sealed class GetFinalSettlementPreviewQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetFinalSettlementPreviewQuery, Result<FinalSettlementResultDto>>
{
    public async Task<Result<FinalSettlementResultDto>> Handle(GetFinalSettlementPreviewQuery request, CancellationToken cancellationToken)
    {
        var offboardingCase = await dbContext.OffboardingCases.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CaseId, cancellationToken);

        if (offboardingCase is null)
            return Result.Failure<FinalSettlementResultDto>(Error.NotFound("OffboardingCase.NotFound", $"Offboarding case '{request.CaseId}' was not found."));

        var employee = await dbContext.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == offboardingCase.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<FinalSettlementResultDto>(Error.NotFound("Employee.NotFound", $"Employee '{offboardingCase.EmployeeId}' was not found."));

        var result = await FinalSettlementCalculator.ComputeAsync(dbContext, employee, offboardingCase.LastWorkingDate, cancellationToken);

        return Result.Success(result);
    }
}
