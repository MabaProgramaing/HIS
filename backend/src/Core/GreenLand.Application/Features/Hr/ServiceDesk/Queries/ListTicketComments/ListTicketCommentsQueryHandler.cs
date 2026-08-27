using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ServiceDesk.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Queries.ListTicketComments;

public sealed class ListTicketCommentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListTicketCommentsQuery, Result<List<TicketCommentDto>>>
{
    public async Task<Result<List<TicketCommentDto>>> Handle(ListTicketCommentsQuery request, CancellationToken cancellationToken)
    {
        var comments = await dbContext.TicketComments.AsNoTracking()
            .Where(c => c.TicketId == request.TicketId)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new TicketCommentDto(c.Id, c.TicketId, c.AuthorEmployeeId, c.AuthorName, c.Body, c.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(comments);
    }
}
