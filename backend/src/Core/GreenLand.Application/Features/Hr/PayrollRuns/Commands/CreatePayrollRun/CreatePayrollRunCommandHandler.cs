using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.CreatePayrollRun;

public sealed class CreatePayrollRunCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<CreatePayrollRunCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePayrollRunCommand request, CancellationToken cancellationToken)
    {
        var numberTaken = await dbContext.PayrollRuns.AsNoTracking()
            .AnyAsync(r => r.PayrollRunNumber == request.PayrollRunNumber.Trim().ToUpper(), cancellationToken);

        if (numberTaken)
            return Result.Failure<Guid>(Error.Conflict("PayrollRun.NumberTaken", $"Payroll run number '{request.PayrollRunNumber}' is already in use."));

        if (request.FacilityId is not null && await unitOfWork.Repository<Facility>().GetByIdAsync(request.FacilityId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", $"Facility '{request.FacilityId}' was not found."));

        if (request.AdjustsPayrollRunId is not null && await unitOfWork.Repository<PayrollRun>().GetByIdAsync(request.AdjustsPayrollRunId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.AdjustsPayrollRunId}' was not found."));

        var run = PayrollRun.Create(
            request.PayrollRunNumber, request.FacilityId, request.RunType, request.PayPeriodStart, request.PayPeriodEnd, request.AdjustsPayrollRunId,
            currentUser.UserId);

        await unitOfWork.Repository<PayrollRun>().AddAsync(run, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(run.Id);
    }
}
