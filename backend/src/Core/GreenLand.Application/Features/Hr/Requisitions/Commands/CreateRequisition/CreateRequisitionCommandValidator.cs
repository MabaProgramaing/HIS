using FluentValidation;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.CreateRequisition;

public sealed class CreateRequisitionCommandValidator : AbstractValidator<CreateRequisitionCommand>
{
    public CreateRequisitionCommandValidator()
    {
        RuleFor(x => x.RequisitionNumber).NotEmpty().MaximumLength(64);
        RuleFor(x => x.PositionId).NotEmpty();
        RuleFor(x => x.RequisitionType).IsInEnum();
        RuleFor(x => x.VacancyCount).GreaterThan(0);
        RuleFor(x => x.Justification).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Budget).GreaterThanOrEqualTo(0).When(x => x.Budget is not null);
        RuleFor(x => x.ExpectedSalaryMin).GreaterThanOrEqualTo(0).When(x => x.ExpectedSalaryMin is not null);
        RuleFor(x => x.ExpectedSalaryMax).GreaterThanOrEqualTo(0).When(x => x.ExpectedSalaryMax is not null);
        RuleFor(x => x.HiringManagerId).NotEmpty();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.RecruitmentChannel).IsInEnum();
        RuleFor(x => x.ReplacementEmployeeId).NotEmpty().When(x => x.RequisitionType == Domain.Entities.Hr.RequisitionType.Replacement);
    }
}
