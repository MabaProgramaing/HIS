using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalReference.Admin;

public sealed class CreateDiagnosisDefinitionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateDiagnosisDefinitionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateDiagnosisDefinitionCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await dbContext.DiagnosisDefinitions.AsNoTracking().AnyAsync(d => d.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict(
                "DiagnosisDefinition.Exists", $"A diagnosis definition with code '{code}' already exists."));

        var definition = DiagnosisDefinition.Create(
            code, request.NameEn, request.NameAr, request.Chapter, request.SynonymsCsv,
            request.StandardCode, request.CodingSystem, request.CodingSystemVersion);
        await unitOfWork.Repository<DiagnosisDefinition>().AddAsync(definition, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(definition.Id);
    }
}

public sealed class UpdateDiagnosisDefinitionCommandHandler(
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateDiagnosisDefinitionCommand, Result>
{
    public async Task<Result> Handle(UpdateDiagnosisDefinitionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DiagnosisDefinition>();
        var definition = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (definition is null)
            return Result.Failure(Error.NotFound(
                "DiagnosisDefinition.NotFound", $"Diagnosis definition '{request.Id}' was not found."));

        definition.Update(
            request.NameEn, request.NameAr, request.Chapter, request.SynonymsCsv,
            request.StandardCode, request.CodingSystem, request.CodingSystemVersion, request.DisplayOrder);
        repository.Update(definition);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class CreateMedicationDefinitionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateMedicationDefinitionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateMedicationDefinitionCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await dbContext.MedicationDefinitions.AsNoTracking().AnyAsync(m => m.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict(
                "MedicationDefinition.Exists", $"A medication definition with code '{code}' already exists."));

        var definition = MedicationDefinition.Create(
            code, request.NameEn, request.NameAr, request.GenericName, request.BrandName,
            request.Form, request.Strength, request.DefaultRouteCode, request.DefaultDoseUnitCode,
            request.IsHighAlert, request.IsControlled, request.SynonymsCsv,
            request.StandardCode, request.CodingSystem);
        await unitOfWork.Repository<MedicationDefinition>().AddAsync(definition, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(definition.Id);
    }
}

public sealed class UpdateMedicationDefinitionCommandHandler(
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateMedicationDefinitionCommand, Result>
{
    public async Task<Result> Handle(UpdateMedicationDefinitionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<MedicationDefinition>();
        var definition = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (definition is null)
            return Result.Failure(Error.NotFound(
                "MedicationDefinition.NotFound", $"Medication definition '{request.Id}' was not found."));

        definition.Update(
            request.NameEn, request.NameAr, request.GenericName, request.BrandName, request.Form,
            request.Strength, request.DefaultRouteCode, request.DefaultDoseUnitCode,
            request.IsHighAlert, request.IsControlled, request.SynonymsCsv,
            request.StandardCode, request.CodingSystem, request.DisplayOrder);
        repository.Update(definition);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class CreateProcedureDefinitionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateProcedureDefinitionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateProcedureDefinitionCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await dbContext.ProcedureDefinitions.AsNoTracking().AnyAsync(p => p.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict(
                "ProcedureDefinition.Exists", $"A procedure definition with code '{code}' already exists."));

        var definition = ProcedureDefinition.Create(
            code, request.NameEn, request.NameAr, request.Category, request.Specialty,
            request.DefaultDurationMinutes, request.IsSurgical, request.RequiresAnesthesia,
            request.RequiresOperatingRoom, request.RequiresConsent, request.SynonymsCsv,
            request.StandardCode, request.CodingSystem);
        await unitOfWork.Repository<ProcedureDefinition>().AddAsync(definition, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(definition.Id);
    }
}

public sealed class UpdateProcedureDefinitionCommandHandler(
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateProcedureDefinitionCommand, Result>
{
    public async Task<Result> Handle(UpdateProcedureDefinitionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ProcedureDefinition>();
        var definition = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (definition is null)
            return Result.Failure(Error.NotFound(
                "ProcedureDefinition.NotFound", $"Procedure definition '{request.Id}' was not found."));

        definition.Update(
            request.NameEn, request.NameAr, request.Category, request.Specialty,
            request.DefaultDurationMinutes, request.IsSurgical, request.RequiresAnesthesia,
            request.RequiresOperatingRoom, request.RequiresConsent, request.SynonymsCsv,
            request.StandardCode, request.CodingSystem, request.DisplayOrder);
        repository.Update(definition);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class CreateLabTestDefinitionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateLabTestDefinitionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateLabTestDefinitionCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await dbContext.LabTestDefinitions.AsNoTracking().AnyAsync(l => l.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict(
                "LabTestDefinition.Exists", $"A lab test definition with code '{code}' already exists."));

        var definition = LabTestDefinition.Create(
            code, request.NameEn, request.NameAr, request.Category, request.SpecimenType,
            request.DefaultUnitCode, request.ReferenceRangeLow, request.ReferenceRangeHigh,
            request.SynonymsCsv, request.StandardCode, request.CodingSystem);
        await unitOfWork.Repository<LabTestDefinition>().AddAsync(definition, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(definition.Id);
    }
}

public sealed class UpdateLabTestDefinitionCommandHandler(
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateLabTestDefinitionCommand, Result>
{
    public async Task<Result> Handle(UpdateLabTestDefinitionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LabTestDefinition>();
        var definition = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (definition is null)
            return Result.Failure(Error.NotFound(
                "LabTestDefinition.NotFound", $"Lab test definition '{request.Id}' was not found."));

        definition.Update(
            request.NameEn, request.NameAr, request.Category, request.SpecimenType,
            request.DefaultUnitCode, request.ReferenceRangeLow, request.ReferenceRangeHigh,
            request.SynonymsCsv, request.StandardCode, request.CodingSystem, request.DisplayOrder);
        repository.Update(definition);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class CreateRadiologyStudyDefinitionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateRadiologyStudyDefinitionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRadiologyStudyDefinitionCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await dbContext.RadiologyStudyDefinitions.AsNoTracking().AnyAsync(r => r.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict(
                "RadiologyStudyDefinition.Exists", $"A radiology study definition with code '{code}' already exists."));

        var definition = RadiologyStudyDefinition.Create(
            code, request.NameEn, request.Modality, request.NameAr, request.BodyRegion,
            request.RequiresContrast, request.SynonymsCsv, request.StandardCode, request.CodingSystem);
        await unitOfWork.Repository<RadiologyStudyDefinition>().AddAsync(definition, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(definition.Id);
    }
}

public sealed class UpdateRadiologyStudyDefinitionCommandHandler(
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateRadiologyStudyDefinitionCommand, Result>
{
    public async Task<Result> Handle(UpdateRadiologyStudyDefinitionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RadiologyStudyDefinition>();
        var definition = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (definition is null)
            return Result.Failure(Error.NotFound(
                "RadiologyStudyDefinition.NotFound", $"Radiology study definition '{request.Id}' was not found."));

        definition.Update(
            request.NameEn, request.NameAr, request.Modality, request.BodyRegion, request.RequiresContrast,
            request.SynonymsCsv, request.StandardCode, request.CodingSystem, request.DisplayOrder);
        repository.Update(definition);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class SetClinicalDefinitionActiveCommandHandler(
    IUnitOfWork unitOfWork)
    : IRequestHandler<SetClinicalDefinitionActiveCommand, Result>
{
    public async Task<Result> Handle(SetClinicalDefinitionActiveCommand request, CancellationToken cancellationToken)
    {
        switch (request.Kind)
        {
            case ClinicalDefinitionKind.Diagnosis:
                return await ToggleAsync<DiagnosisDefinition>(request, d =>
                {
                    if (request.IsActive) d.Activate(); else d.Deactivate();
                }, cancellationToken);
            case ClinicalDefinitionKind.Medication:
                return await ToggleAsync<MedicationDefinition>(request, d =>
                {
                    if (request.IsActive) d.Activate(); else d.Deactivate();
                }, cancellationToken);
            case ClinicalDefinitionKind.Procedure:
                return await ToggleAsync<ProcedureDefinition>(request, d =>
                {
                    if (request.IsActive) d.Activate(); else d.Deactivate();
                }, cancellationToken);
            case ClinicalDefinitionKind.LabTest:
                return await ToggleAsync<LabTestDefinition>(request, d =>
                {
                    if (request.IsActive) d.Activate(); else d.Deactivate();
                }, cancellationToken);
            case ClinicalDefinitionKind.RadiologyStudy:
                return await ToggleAsync<RadiologyStudyDefinition>(request, d =>
                {
                    if (request.IsActive) d.Activate(); else d.Deactivate();
                }, cancellationToken);
            default:
                return Result.Failure(Error.Validation(
                    "ClinicalDefinition.UnknownKind", $"Unknown definition kind '{request.Kind}'."));
        }
    }

    private async Task<Result> ToggleAsync<TDefinition>(
        SetClinicalDefinitionActiveCommand request,
        Action<TDefinition> toggle,
        CancellationToken cancellationToken)
        where TDefinition : Domain.Common.AuditableEntity
    {
        var repository = unitOfWork.Repository<TDefinition>();
        var definition = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (definition is null)
            return Result.Failure(Error.NotFound(
                "ClinicalDefinition.NotFound", $"Definition '{request.Id}' was not found."));

        toggle(definition);
        repository.Update(definition);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
