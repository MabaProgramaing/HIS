using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.BusinessRules.Commands.ActivateBusinessRuleDefinition;

public sealed class ActivateBusinessRuleDefinitionCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ActivateBusinessRuleDefinitionCommand, Result>
{
    public async Task<Result> Handle(ActivateBusinessRuleDefinitionCommand request, CancellationToken cancellationToken)
    {
        var rule = await dbContext.BusinessRuleDefinitions.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (rule is null)
            return Result.Failure(Error.NotFound("BusinessRule.NotFound", $"Business rule '{request.Id}' was not found."));

        if (rule.IsActive)
            return Result.Failure(Error.Conflict("BusinessRule.AlreadyActive", "This business rule is already active."));

        rule.Activate();

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
