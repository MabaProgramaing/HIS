using FluentValidation;

namespace GreenLand.Application.Features.Billing.SalesTeams.Commands.CreateSalesTeam;

public sealed class CreateSalesTeamCommandValidator : AbstractValidator<CreateSalesTeamCommand>
{
    public CreateSalesTeamCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}
