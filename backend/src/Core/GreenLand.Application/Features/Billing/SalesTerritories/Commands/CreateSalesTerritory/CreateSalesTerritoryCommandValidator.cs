using FluentValidation;

namespace GreenLand.Application.Features.Billing.SalesTerritories.Commands.CreateSalesTerritory;

public sealed class CreateSalesTerritoryCommandValidator : AbstractValidator<CreateSalesTerritoryCommand>
{
    public CreateSalesTerritoryCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}
