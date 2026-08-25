using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.CreateDisciplinaryCase;

public sealed class CreateDisciplinaryCaseCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateDisciplinaryCaseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateDisciplinaryCaseCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.Validation("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var disciplinaryCase = DisciplinaryCase.Create(
            request.EmployeeId, request.ReportedBy, request.IncidentDate, request.Description, request.Severity);

        await unitOfWork.Repository<DisciplinaryCase>().AddAsync(disciplinaryCase, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(disciplinaryCase.Id);
    }
}
