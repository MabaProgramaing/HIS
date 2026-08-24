using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Commands.CreateClinicalNoteTemplate;

public sealed class CreateClinicalNoteTemplateCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateClinicalNoteTemplateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateClinicalNoteTemplateCommand request, CancellationToken cancellationToken)
    {
        var template = ClinicalNoteTemplate.Create(
            request.Name, request.NoteType, request.RequiresCosignature, request.Specialty, request.Department);

        var repository = unitOfWork.Repository<ClinicalNoteTemplate>();
        await repository.AddAsync(template, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(template.Id);
    }
}
