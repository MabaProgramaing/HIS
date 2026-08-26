using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.BusinessRules.Queries.ListBusinessRuleDefinitions;

public sealed class ListBusinessRuleDefinitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListBusinessRuleDefinitionsQuery, Result<List<BusinessRuleDefinitionDto>>>
{
    public async Task<Result<List<BusinessRuleDefinitionDto>>> Handle(ListBusinessRuleDefinitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.BusinessRuleDefinitions.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Category))
            query = query.Where(r => r.Category == request.Category);

        if (request.IsActive is { } isActive)
            query = query.Where(r => r.IsActive == isActive);

        var items = await query
            .OrderBy(r => r.Category).ThenBy(r => r.Priority)
            .Select(r => new BusinessRuleDefinitionDto(
                r.Id, r.Key, r.Name, r.Category, r.ConditionJson, r.ActionsJson, r.Priority, r.EffectiveFrom, r.EffectiveTo, r.IsActive, r.Version, r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
