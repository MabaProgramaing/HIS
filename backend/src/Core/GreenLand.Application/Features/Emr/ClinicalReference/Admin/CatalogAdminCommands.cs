using FluentValidation;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalReference.Admin;

// Generic-catalog administration (policy §5): create catalogs, manage items, deactivate — never
// delete — values that clinical records may reference.

public sealed record CreateClinicalCatalogCommand(string Code, string NameEn, string? NameAr, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record CreateClinicalCatalogItemCommand(
    Guid CatalogId,
    string Code,
    string NameEn,
    string? NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    Guid? ParentId,
    string? SynonymsCsv,
    string? StandardCode,
    string? CodingSystem,
    int DisplayOrder)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record UpdateClinicalCatalogItemCommand(
    Guid ItemId,
    string NameEn,
    string? NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    Guid? ParentId,
    string? SynonymsCsv,
    string? StandardCode,
    string? CodingSystem,
    int DisplayOrder,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record SetClinicalCatalogItemActiveCommand(Guid ItemId, bool IsActive)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed class CreateClinicalCatalogCommandValidator : AbstractValidator<CreateClinicalCatalogCommand>
{
    public CreateClinicalCatalogCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(100)
            .Matches("^[a-z0-9-]+$").WithMessage("Catalog code may only contain lowercase letters, digits and dashes.");
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameAr).MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public sealed class CreateClinicalCatalogItemCommandValidator : AbstractValidator<CreateClinicalCatalogItemCommand>
{
    public CreateClinicalCatalogItemCommandValidator()
    {
        RuleFor(x => x.CatalogId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(100);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(300);
        RuleFor(x => x.NameAr).MaximumLength(300);
        RuleFor(x => x.DescriptionEn).MaximumLength(1000);
        RuleFor(x => x.DescriptionAr).MaximumLength(1000);
        RuleFor(x => x.SynonymsCsv).MaximumLength(1000);
        RuleFor(x => x.StandardCode).MaximumLength(100);
        RuleFor(x => x.CodingSystem).MaximumLength(50);
    }
}

public sealed class UpdateClinicalCatalogItemCommandValidator : AbstractValidator<UpdateClinicalCatalogItemCommand>
{
    public UpdateClinicalCatalogItemCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(300);
        RuleFor(x => x.NameAr).MaximumLength(300);
        RuleFor(x => x.DescriptionEn).MaximumLength(1000);
        RuleFor(x => x.DescriptionAr).MaximumLength(1000);
        RuleFor(x => x.SynonymsCsv).MaximumLength(1000);
        RuleFor(x => x.StandardCode).MaximumLength(100);
        RuleFor(x => x.CodingSystem).MaximumLength(50);
    }
}
