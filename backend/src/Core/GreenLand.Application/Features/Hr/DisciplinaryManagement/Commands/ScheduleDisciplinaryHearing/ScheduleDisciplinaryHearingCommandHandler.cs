using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ScheduleDisciplinaryHearing;

public sealed class ScheduleDisciplinaryHearingCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ScheduleDisciplinaryHearingCommand, Result>
{
    public async Task<Result> Handle(ScheduleDisciplinaryHearingCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DisciplinaryCase>();
        var disciplinaryCase = await repository.GetByIdAsync(request.CaseId, cancellationToken);

        if (disciplinaryCase is null)
            return Result.Failure(Error.NotFound("DisciplinaryCase.NotFound", $"Disciplinary case '{request.CaseId}' was not found."));

        if (disciplinaryCase.Status != DisciplinaryCaseStatus.UnderInvestigation)
            return Result.Failure(Error.Conflict("DisciplinaryCase.NotUnderInvestigation", "Only a case under investigation can have a hearing scheduled."));

        disciplinaryCase.ScheduleHearing(request.HearingDate, request.HearingNotes);
        repository.Update(disciplinaryCase);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
