using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.StartDisciplinaryInvestigation;

/// <summary><see cref="DisciplinaryCase.StartInvestigation"/> has its own status guard, but the handler
/// prechecks it explicitly so a mismatched case status returns a <see cref="Result"/> failure instead of
/// letting the entity's <see cref="InvalidOperationException"/> escape as a raw 500.</summary>
public sealed class StartDisciplinaryInvestigationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<StartDisciplinaryInvestigationCommand, Result>
{
    public async Task<Result> Handle(StartDisciplinaryInvestigationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DisciplinaryCase>();
        var disciplinaryCase = await repository.GetByIdAsync(request.CaseId, cancellationToken);

        if (disciplinaryCase is null)
            return Result.Failure(Error.NotFound("DisciplinaryCase.NotFound", $"Disciplinary case '{request.CaseId}' was not found."));

        if (disciplinaryCase.Status != DisciplinaryCaseStatus.Reported)
            return Result.Failure(Error.Conflict("DisciplinaryCase.NotReported", "Only a reported case can move into investigation."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.InvestigatorId, cancellationToken) is null)
            return Result.Failure(Error.Validation("Employee.NotFound", $"Employee '{request.InvestigatorId}' was not found."));

        disciplinaryCase.StartInvestigation(request.InvestigatorId);
        repository.Update(disciplinaryCase);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
