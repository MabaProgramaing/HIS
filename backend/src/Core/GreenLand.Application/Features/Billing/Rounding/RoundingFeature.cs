using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Rounding;

/// <summary>Reads the configured rounding rules (spec §94), or the defaults that reproduce the system's figures
/// from before rounding was configurable.</summary>
public static class RoundingRulesLoader
{
    public static async Task<RoundingRules> LoadAsync(IApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        var policy = await dbContext.RoundingPolicies.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        return policy?.ToRules() ?? RoundingRules.Default;
    }
}

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record RoundingRuleDto(int Decimals, RoundingMethod Method);

/// <param name="IsConfigured">False while no policy is saved and the defaults apply.</param>
public sealed record RoundingPolicyDto(
    RoundingRuleDto Price,
    RoundingRuleDto Line,
    RoundingRuleDto Invoice,
    RoundingRuleDto Tax,
    RoundingRuleDto ExchangeRate,
    RoundingMethod CurrencyMethod,
    bool IsConfigured,
    decimal? CashRoundingIncrement = null);

// ---- Query -------------------------------------------------------------------------------------

public sealed record GetRoundingPolicyQuery : IQuery<Result<RoundingPolicyDto>>, IRequirePermission
{
    public string PermissionCode => "billing:rounding-policy:read";
}

public sealed class GetRoundingPolicyQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetRoundingPolicyQuery, Result<RoundingPolicyDto>>
{
    public async Task<Result<RoundingPolicyDto>> Handle(GetRoundingPolicyQuery request, CancellationToken cancellationToken)
    {
        var policy = await dbContext.RoundingPolicies.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        var rules = policy?.ToRules() ?? RoundingRules.Default;

        return Result.Success(new RoundingPolicyDto(
            Dto(rules.Price), Dto(rules.Line), Dto(rules.Invoice), Dto(rules.Tax), Dto(rules.ExchangeRate), rules.CurrencyMethod,
            policy is not null, policy?.CashRoundingIncrement));
    }

    private static RoundingRuleDto Dto(RoundingRule rule) => new(rule.Decimals, rule.Method);
}

// ---- Command -----------------------------------------------------------------------------------

/// <summary>Sets the rounding rules. Drafts priced under the previous rules are refused at posting and must be
/// recreated, as for any other pricing configuration change.</summary>
public sealed record SetRoundingPolicyCommand(
    RoundingRuleDto Price,
    RoundingRuleDto Line,
    RoundingRuleDto Invoice,
    RoundingRuleDto Tax,
    RoundingRuleDto ExchangeRate,
    RoundingMethod CurrencyMethod,
    decimal? CashRoundingIncrement = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:rounding-policy:write";
}

public sealed class SetRoundingPolicyCommandValidator : AbstractValidator<SetRoundingPolicyCommand>
{
    public SetRoundingPolicyCommandValidator()
    {
        RuleFor(x => x.Price).NotNull().SetValidator(new RuleValidator(RoundingRules.MaxAmountDecimals));
        RuleFor(x => x.Line).NotNull().SetValidator(new RuleValidator(RoundingRules.MaxAmountDecimals));
        RuleFor(x => x.Invoice).NotNull().SetValidator(new RuleValidator(RoundingRules.MaxAmountDecimals));
        RuleFor(x => x.Tax).NotNull().SetValidator(new RuleValidator(RoundingRules.MaxAmountDecimals));
        RuleFor(x => x.ExchangeRate).NotNull().SetValidator(new RuleValidator(RoundingRules.MaxRateDecimals));
        RuleFor(x => x.CurrencyMethod).IsInEnum();
        RuleFor(x => x.CashRoundingIncrement).GreaterThan(0m).LessThanOrEqualTo(1m).When(x => x.CashRoundingIncrement is not null);
    }

    private sealed class RuleValidator : AbstractValidator<RoundingRuleDto>
    {
        public RuleValidator(int maxDecimals)
        {
            RuleFor(r => r.Decimals).InclusiveBetween(0, maxDecimals);
            RuleFor(r => r.Method).IsInEnum();
        }
    }
}

public sealed class SetRoundingPolicyCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SetRoundingPolicyCommand, Result>
{
    public async Task<Result> Handle(SetRoundingPolicyCommand request, CancellationToken cancellationToken)
    {
        var rules = new RoundingRules(
            Rule(request.Price), Rule(request.Line), Rule(request.Invoice), Rule(request.Tax), Rule(request.ExchangeRate), request.CurrencyMethod);

        var policy = await dbContext.RoundingPolicies.FirstOrDefaultAsync(cancellationToken);

        try
        {
            if (policy is null)
            {
                policy = RoundingPolicy.Create(rules);
                policy.SetCashRounding(request.CashRoundingIncrement);
                await unitOfWork.Repository<RoundingPolicy>().AddAsync(policy, cancellationToken);
            }
            else
            {
                policy.Configure(rules);
                policy.SetCashRounding(request.CashRoundingIncrement);
                unitOfWork.Repository<RoundingPolicy>().Update(policy);
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("RoundingPolicy.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    private static RoundingRule Rule(RoundingRuleDto dto) => new(dto.Decimals, dto.Method);
}
