using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Letters.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Letters.Queries.GetGeneratedLetterById;

public sealed class GetGeneratedLetterByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetGeneratedLetterByIdQuery, Result<GeneratedLetterDto>>
{
    public async Task<Result<GeneratedLetterDto>> Handle(GetGeneratedLetterByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from l in dbContext.GeneratedLetters.AsNoTracking()
            where l.Id == request.Id
            join t in dbContext.LetterTemplates.AsNoTracking() on l.TemplateId equals t.Id
            join e in dbContext.Employees.AsNoTracking() on l.EmployeeId equals e.Id
            select new GeneratedLetterDto(
                l.Id, l.LetterNumber, l.TemplateId, t.Name, t.LetterType.ToString(), l.EmployeeId,
                e.Name.MiddleName == null ? e.Name.FirstName + " " + e.Name.LastName : e.Name.FirstName + " " + e.Name.MiddleName + " " + e.Name.LastName,
                e.EmployeeNumber, l.RenderedContent, l.GeneratedBy, l.SignedBy, l.SignedAt, l.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<GeneratedLetterDto>(Error.NotFound("GeneratedLetter.NotFound", $"Generated letter '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
