using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.CreateSalaryStep;

/// <summary>Guards the step's amount against its parent <see cref="SalaryBand"/>'s Min/Max range here, in
/// the handler -- the entity itself has no reference back to the band's range to check against.</summary>
public sealed class CreateSalaryStepCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSalaryStepCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSalaryStepCommand request, CancellationToken cancellationToken)
    {
        var band = await unitOfWork.Repository<SalaryBand>().GetByIdAsync(request.SalaryBandId, cancellationToken);

        if (band is null)
            return Result.Failure<Guid>(Error.NotFound("SalaryBand.NotFound", $"Salary band '{request.SalaryBandId}' was not found."));

        if (request.Amount < band.MinSalary || request.Amount > band.MaxSalary)
            return Result.Failure<Guid>(Error.Validation("SalaryStep.OutOfRange", $"Step amount must be between {band.MinSalary} and {band.MaxSalary} for this band."));

        var stepNumberTaken = await dbContext.SalarySteps.AsNoTracking()
            .AnyAsync(s => s.SalaryBandId == request.SalaryBandId && s.StepNumber == request.StepNumber, cancellationToken);

        if (stepNumberTaken)
            return Result.Failure<Guid>(Error.Conflict("SalaryStep.NumberTaken", $"Step number {request.StepNumber} already exists for this band."));

        var step = SalaryStep.Create(request.SalaryBandId, request.StepNumber, request.Amount);

        await unitOfWork.Repository<SalaryStep>().AddAsync(step, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(step.Id);
    }
}
