using FluentValidation;

namespace GreenLand.Application.Features.Emr.Adt.Commands.ManageStructure;

public sealed class CreateWardCommandValidator : AbstractValidator<CreateWardCommand>
{
    public CreateWardCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameAr).MaximumLength(200);
    }
}

public sealed class CreateRoomCommandValidator : AbstractValidator<CreateRoomCommand>
{
    public CreateRoomCommandValidator()
    {
        RuleFor(x => x.WardId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.NameEn).MaximumLength(200);
    }
}

public sealed class CreateBedCommandValidator : AbstractValidator<CreateBedCommand>
{
    public CreateBedCommandValidator()
    {
        RuleFor(x => x.RoomId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
    }
}
