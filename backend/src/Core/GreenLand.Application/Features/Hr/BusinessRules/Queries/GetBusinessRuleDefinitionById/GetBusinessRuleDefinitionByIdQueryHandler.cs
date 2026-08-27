using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.BusinessRules.Queries.GetBusinessRuleDefinitionById;

public sealed class GetBusinessRuleDefinitionByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetBusinessRuleDefinitionByIdQuery, Result<BusinessRuleDefinitionDto>>
{
    public async Task<Result<BusinessRuleDefinitionDto>> Handle(GetBusinessRuleDefinitionByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.BusinessRuleDefinitions.AsNoTracking()
            .Where(r => r.Id == request.Id)
            .Select(r => new BusinessRuleDefinitionDto(
                r.Id, r.Key, r.Name, r.Category, r.ConditionJson, r.ActionsJson, r.Priority, r.EffectiveFrom, r.EffectiveTo, r.IsActive, r.Version, r.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<BusinessRuleDefinitionDto>(Error.NotFound("BusinessRule.NotFound", $"Business rule '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
