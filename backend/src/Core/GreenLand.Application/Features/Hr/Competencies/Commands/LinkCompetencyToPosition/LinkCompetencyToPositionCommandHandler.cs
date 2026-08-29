using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Competencies.Commands.LinkCompetencyToPosition;

public sealed class LinkCompetencyToPositionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<LinkCompetencyToPositionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(LinkCompetencyToPositionCommand request, CancellationToken cancellationToken)
    {
        var positionExists = await dbContext.Positions.AsNoTracking().AnyAsync(p => p.Id == request.PositionId, cancellationToken);

        if (!positionExists)
            return Result.Failure<Guid>(Error.Validation("PositionCompetency.InvalidPosition", "The specified position does not exist."));

        var competencyExists = await dbContext.Competencies.AsNoTracking().AnyAsync(c => c.Id == request.CompetencyId, cancellationToken);

        if (!competencyExists)
            return Result.Failure<Guid>(Error.Validation("PositionCompetency.InvalidCompetency", "The specified competency does not exist."));

        var alreadyLinked = await dbContext.PositionCompetencies.AsNoTracking()
            .AnyAsync(p => p.PositionId == request.PositionId && p.CompetencyId == request.CompetencyId, cancellationToken);

        if (alreadyLinked)
            return Result.Failure<Guid>(Error.Conflict("PositionCompetency.AlreadyLinked", "This competency is already linked to this position."));

        var link = PositionCompetency.Create(request.PositionId, request.CompetencyId, request.IsMandatory, request.RequiredLevel);

        await unitOfWork.Repository<PositionCompetency>().AddAsync(link, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(link.Id);
    }
}
