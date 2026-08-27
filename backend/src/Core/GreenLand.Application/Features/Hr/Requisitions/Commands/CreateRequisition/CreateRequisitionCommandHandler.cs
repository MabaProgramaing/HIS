using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.NumberingSequences;
using GreenLand.Application.Features.Hr.Requisitions.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.CreateRequisition;

public sealed class CreateRequisitionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateRequisitionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRequisitionCommand request, CancellationToken cancellationToken)
    {
        var position = await dbContext.Positions.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PositionId, cancellationToken);

        if (position is null)
            return Result.Failure<Guid>(Error.Validation("Requisition.InvalidPosition", "The specified position does not exist."));

        if (position.Status != PositionStatus.Vacant)
            return Result.Failure<Guid>(Error.Conflict("Requisition.PositionNotVacant", "A requisition can only be raised for a vacant position."));

        string requisitionNumber;

        if (string.IsNullOrWhiteSpace(request.RequisitionNumber))
        {
            var generated = await NumberingSequenceResolver.GenerateNumberAsync(
                unitOfWork, NumberingSequenceType.RequisitionNumber, position.FacilityId, "Requisition", "requisition number", cancellationToken);

            if (generated.IsFailure)
                return Result.Failure<Guid>(generated.FirstError);

            requisitionNumber = generated.Value;
        }
        else
        {
            requisitionNumber = request.RequisitionNumber.Trim();
        }

        // Normalized here (not just inside RecruitmentRequisition.Create) so the uniqueness check below
        // compares against exactly what will actually be persisted, for both an explicit and generated number.
        requisitionNumber = requisitionNumber.ToUpperInvariant();

        var hiringManagerExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.HiringManagerId, cancellationToken);

        if (!hiringManagerExists)
            return Result.Failure<Guid>(Error.Validation("Requisition.InvalidHiringManager", "The specified hiring manager does not exist."));

        if (request.RecruiterId is not null)
        {
            var recruiterExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.RecruiterId, cancellationToken);

            if (!recruiterExists)
                return Result.Failure<Guid>(Error.Validation("Requisition.InvalidRecruiter", "The specified recruiter does not exist."));
        }

        if (request.ReplacementEmployeeId is not null)
        {
            var replacementExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.ReplacementEmployeeId, cancellationToken);

            if (!replacementExists)
                return Result.Failure<Guid>(Error.Validation("Requisition.InvalidReplacementEmployee", "The specified replacement employee does not exist."));
        }

        var repository = unitOfWork.Repository<RecruitmentRequisition>();

        var existing = await repository.FirstOrDefaultAsync(new RequisitionByNumberSpec(requisitionNumber), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Requisition.NumberTaken", $"Requisition number '{requisitionNumber}' is already in use."));

        var requisition = RecruitmentRequisition.Create(
            requisitionNumber,
            request.PositionId,
            request.RequisitionType,
            request.ReplacementEmployeeId,
            request.VacancyCount,
            request.Justification,
            request.Budget,
            request.ExpectedSalaryMin,
            request.ExpectedSalaryMax,
            request.HiringManagerId,
            request.RecruiterId,
            request.Priority,
            request.RequiredHireDate,
            request.RecruitmentChannel);

        await repository.AddAsync(requisition, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(requisition.Id);
    }
}
