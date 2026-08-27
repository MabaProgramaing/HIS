using FluentValidation;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.Commands.PlaceClinicalOrder;

public sealed class PlaceClinicalOrderCommandValidator : AbstractValidator<PlaceClinicalOrderCommand>
{
    public PlaceClinicalOrderCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.OrderType).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.ClinicalIndication).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Instructions).MaximumLength(2000);
        RuleFor(x => x.LabTestDefinitionId).Null()
            .When(x => x.OrderType != Domain.Entities.Emr.OrderType.Laboratory)
            .WithMessage("A lab-test reference is only valid on a Laboratory order.");
        RuleFor(x => x.RadiologyStudyDefinitionId).Null()
            .When(x => x.OrderType != Domain.Entities.Emr.OrderType.Imaging)
            .WithMessage("A radiology-study reference is only valid on an Imaging order.");
        RuleFor(x => x.ProcedureDefinitionId).Null()
            .When(x => x.OrderType != Domain.Entities.Emr.OrderType.Procedure)
            .WithMessage("A procedure reference is only valid on a Procedure order.");
    }
}
