using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Letters.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Letters.Queries.GetLetterTemplateById;

public sealed class GetLetterTemplateByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetLetterTemplateByIdQuery, Result<LetterTemplateDto>>
{
    public async Task<Result<LetterTemplateDto>> Handle(GetLetterTemplateByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.LetterTemplates.AsNoTracking()
            .Where(t => t.Id == request.Id)
            .Select(t => new LetterTemplateDto(t.Id, t.Code, t.Name, t.LetterType.ToString(), t.BodyTemplate, t.IsActive, t.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<LetterTemplateDto>(Error.NotFound("LetterTemplate.NotFound", $"Letter template '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
