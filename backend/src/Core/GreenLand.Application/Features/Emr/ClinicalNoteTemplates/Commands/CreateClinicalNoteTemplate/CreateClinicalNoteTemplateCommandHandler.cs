using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Commands.CreateClinicalNoteTemplate;

public sealed class CreateClinicalNoteTemplateCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateClinicalNoteTemplateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateClinicalNoteTemplateCommand request, CancellationToken cancellationToken)
    {
        // Coded specialty/department (structured-data policy §1); the text columns keep the snapshot.
        var specialty = request.Specialty;
        if (request.SpecialtyItemId is { } specialtyItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, specialtyItemId, "specialty", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            specialty = resolved.Value;
        }

        var department = request.Department;
        if (request.DepartmentItemId is { } departmentItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, departmentItemId, "department", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            department = resolved.Value;
        }

        var template = ClinicalNoteTemplate.Create(
            request.Name, request.NoteType, request.RequiresCosignature, specialty, department,
            request.SpecialtyItemId, request.DepartmentItemId);

        var repository = unitOfWork.Repository<ClinicalNoteTemplate>();
        await repository.AddAsync(template, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(template.Id);
    }
}
