using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Labels;

// ---- DTOs ----------------------------------------------------------------------------------------

public sealed record PharmacyLabelTemplateDto(
    Guid Id,
    string Code,
    string NameEn,
    string? NameAr,
    PharmacyLabelClass LabelClass,
    Guid? FacilityId,
    decimal WidthMm,
    decimal HeightMm,
    LabelLanguageOrder LanguageOrder,
    IReadOnlyList<LabelBlock> Blocks,
    IReadOnlyList<LabelBlock> MandatoryBlocks,
    bool IsDefault,
    bool IsActive);

public sealed record LabelPrintRecordDto(
    Guid Id,
    Guid PharmacyLabelTemplateId,
    string TemplateCode,
    PharmacyLabelClass LabelClass,
    Guid DispenseId,
    string DispenseNumber,
    Guid? DispenseLineId,
    int Copies,
    bool IsReprint,
    Guid? ReprintReasonItemId,
    string? ReprintReasonName,
    string? ReprintComment,
    Guid PrintedByUserId,
    string? PrintedByName,
    DateTimeOffset PrintedAt);

// ---- Templates -----------------------------------------------------------------------------------
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]

public sealed record PharmacyLabelTemplatesQuery(
    PharmacyLabelClass? LabelClass = null,
    Guid? FacilityId = null,
    bool ActiveOnly = true) : IQuery<Result<IReadOnlyList<PharmacyLabelTemplateDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:label-templates:read";
}

public sealed class PharmacyLabelTemplatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<PharmacyLabelTemplatesQuery, Result<IReadOnlyList<PharmacyLabelTemplateDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyLabelTemplateDto>>> Handle(
        PharmacyLabelTemplatesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PharmacyLabelTemplates.AsNoTracking();

        if (request.ActiveOnly)
            query = query.Where(t => t.IsActive);

        if (request.LabelClass is { } labelClass)
            query = query.Where(t => t.LabelClass == labelClass);

        if (request.FacilityId is { } facilityId)
            query = query.Where(t => t.FacilityId == facilityId || t.FacilityId == null);

        var templates = await query.ToListAsync(cancellationToken);

        var dtos = templates
            .OrderBy(t => t.LabelClass)
            .ThenByDescending(t => t.IsDefault)
            .ThenBy(t => t.Code)
            .Select(ToDto)
            .ToList();

        return Result.Success<IReadOnlyList<PharmacyLabelTemplateDto>>(dtos);
    }

    internal static PharmacyLabelTemplateDto ToDto(PharmacyLabelTemplate template) =>
        new(
            template.Id,
            template.Code,
            template.NameEn,
            template.NameAr,
            template.LabelClass,
            template.FacilityId,
            template.WidthMm,
            template.HeightMm,
            template.LanguageOrder,
            [.. template.Blocks()],
            [.. PharmacyLabelTemplate.MandatoryBlocks(template.LabelClass)],
            template.IsDefault,
            template.IsActive);
}
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

public sealed record SavePharmacyLabelTemplateCommand(
    Guid? Id,
    string Code,
    string NameEn,
    string? NameAr,
    PharmacyLabelClass LabelClass,
    Guid? FacilityId,
    decimal WidthMm,
    decimal HeightMm,
    LabelLanguageOrder LanguageOrder,
    IReadOnlyList<LabelBlock> Blocks,
    bool IsDefault = false) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:label-templates:govern";

    public string EntityName => "PharmacyLabelTemplate";
}

public sealed class SavePharmacyLabelTemplateCommandValidator : AbstractValidator<SavePharmacyLabelTemplateCommand>
{
    public SavePharmacyLabelTemplateCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.WidthMm).GreaterThan(0).LessThanOrEqualTo(300);
        RuleFor(x => x.HeightMm).GreaterThan(0).LessThanOrEqualTo(300);
        RuleFor(x => x.Blocks).NotEmpty();
    }
}

/// <summary>
/// Creates or edits a label layout (spec §26). The mandatory set for the class is enforced by the
/// entity, so a template that would print a compounded label without its beyond-use date is refused
/// here rather than discovered on a ward.
/// </summary>
public sealed class SavePharmacyLabelTemplateCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SavePharmacyLabelTemplateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SavePharmacyLabelTemplateCommand request, CancellationToken cancellationToken)
    {
        var template = request.Id is { } id
            ? await dbContext.PharmacyLabelTemplates.FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            : null;

        if (request.Id is not null && template is null)
            return Result.Failure<Guid>(Error.NotFound("LabelTemplate.NotFound", "That label template no longer exists."));

        try
        {
            if (template is null)
            {
                var duplicate = await dbContext.PharmacyLabelTemplates.AsNoTracking()
                    .AnyAsync(t => t.Code == request.Code.Trim().ToUpperInvariant(), cancellationToken);

                if (duplicate)
                    return Result.Failure<Guid>(Error.Conflict("LabelTemplate.DuplicateCode", "A template with that code already exists."));

                template = PharmacyLabelTemplate.Create(
                    request.Code, request.NameEn, request.LabelClass, request.WidthMm, request.HeightMm,
                    request.FacilityId, request.NameAr, request.LanguageOrder, request.IsDefault);

                dbContext.PharmacyLabelTemplates.Add(template);
            }

            template.Update(request.NameEn, request.NameAr, request.WidthMm, request.HeightMm, request.LanguageOrder, request.Blocks);
            template.Activate();

            if (request.IsDefault)
                template.MakeDefault();
            else
                template.ClearDefault();
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("LabelTemplate.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("LabelTemplate.MandatoryBlockMissing", ex.Message));
        }

        // One default per class and facility: two defaults is a coin toss at print time.
        if (request.IsDefault)
        {
            var siblings = await dbContext.PharmacyLabelTemplates
                .Where(t => t.LabelClass == request.LabelClass
                            && t.FacilityId == request.FacilityId
                            && t.Id != template.Id
                            && t.IsDefault)
                .ToListAsync(cancellationToken);

            foreach (var sibling in siblings)
                sibling.ClearDefault();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(template.Id);
    }
}

// ---- Which template a label uses -------------------------------------------------------------------

/// <summary>
/// Picks the template for a class: the facility's default, else the enterprise default, else any
/// active template for that class. The same three-step resolution as every other pharmacy policy, so
/// a facility overrides one class without copying the rest.
/// </summary>
public interface IPharmacyLabelTemplateResolver
{
    Task<PharmacyLabelTemplate?> ResolveAsync(PharmacyLabelClass labelClass, Guid? facilityId, CancellationToken cancellationToken);
}

public sealed class PharmacyLabelTemplateResolver(IApplicationDbContext dbContext) : IPharmacyLabelTemplateResolver
{
    public async Task<PharmacyLabelTemplate?> ResolveAsync(
        PharmacyLabelClass labelClass, Guid? facilityId, CancellationToken cancellationToken)
    {
        var candidates = await dbContext.PharmacyLabelTemplates.AsNoTracking()
            .Where(t => t.IsActive && t.LabelClass == labelClass && (t.FacilityId == facilityId || t.FacilityId == null))
            .ToListAsync(cancellationToken);

        return candidates.FirstOrDefault(t => t.FacilityId == facilityId && facilityId is not null && t.IsDefault)
               ?? candidates.FirstOrDefault(t => t.FacilityId == facilityId && facilityId is not null)
               ?? candidates.FirstOrDefault(t => t.FacilityId == null && t.IsDefault)
               ?? candidates.FirstOrDefault(t => t.FacilityId == null);
    }
}

/// <summary>
/// Which class of label a dispensed line needs (spec §26). Derived from the medicine and where it is
/// going rather than chosen by the person printing: a cytotoxic dose is a hazardous label whoever
/// presses the button.
/// </summary>
public static class LabelClassRules
{
    public static PharmacyLabelClass ForLine(
        bool isHazardous,
        bool isControlled,
        bool isCompounded,
        bool isIvAdmixture,
        bool isOutpatient)
    {
        // Ordered by which property most constrains the label. Hazardous first: the warning has to be
        // there even on a controlled cytotoxic, and the controlled class does not carry one.
        if (isHazardous)
            return PharmacyLabelClass.Hazardous;

        if (isIvAdmixture)
            return PharmacyLabelClass.IvAdmixture;

        if (isCompounded)
            return PharmacyLabelClass.Compounded;

        if (isControlled)
            return PharmacyLabelClass.Controlled;

        return isOutpatient ? PharmacyLabelClass.OutpatientPrescription : PharmacyLabelClass.InpatientUnitDose;
    }
}
