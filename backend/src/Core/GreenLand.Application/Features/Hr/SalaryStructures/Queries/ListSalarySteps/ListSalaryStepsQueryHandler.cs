using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SalaryStructures.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Queries.ListSalarySteps;

public sealed class ListSalaryStepsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSalaryStepsQuery, Result<List<SalaryStepDto>>>
{
    public async Task<Result<List<SalaryStepDto>>> Handle(ListSalaryStepsQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.SalarySteps.AsNoTracking()
            .Where(s => s.SalaryBandId == request.SalaryBandId)
            .OrderBy(s => s.StepNumber)
            .Select(s => new SalaryStepDto(s.Id, s.SalaryBandId, s.StepNumber, s.Amount, s.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
