using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.CreateSalaryBand;

public sealed class CreateSalaryBandCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSalaryBandCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSalaryBandCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<JobGrade>().GetByIdAsync(request.JobGradeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("JobGrade.NotFound", $"Job grade '{request.JobGradeId}' was not found."));

        if (request.FacilityId is not null && await unitOfWork.Repository<Facility>().GetByIdAsync(request.FacilityId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", $"Facility '{request.FacilityId}' was not found."));

        var exists = await dbContext.SalaryBands.AsNoTracking()
            .AnyAsync(b => b.JobGradeId == request.JobGradeId && b.FacilityId == request.FacilityId, cancellationToken);

        if (exists)
            return Result.Failure<Guid>(Error.Conflict("SalaryBand.AlreadyExists", "A salary band for this job grade (and facility) already exists."));

        var band = SalaryBand.Create(request.JobGradeId, request.FacilityId, request.MinSalary, request.MidSalary, request.MaxSalary);

        await unitOfWork.Repository<SalaryBand>().AddAsync(band, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(band.Id);
    }
}
