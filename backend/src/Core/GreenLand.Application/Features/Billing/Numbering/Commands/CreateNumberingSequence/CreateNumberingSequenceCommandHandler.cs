using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Numbering.Commands.CreateNumberingSequence;

public sealed class CreateNumberingSequenceCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<CreateNumberingSequenceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateNumberingSequenceCommand request, CancellationToken cancellationToken)
    {
        var fiscalYear = await dbContext.FiscalYears.AsNoTracking().FirstOrDefaultAsync(y => y.Id == request.FiscalYearId, cancellationToken);

        if (fiscalYear is null)
            return Result.Failure<Guid>(Error.Validation("NumberingSequence.InvalidFiscalYear", "The specified fiscal year does not exist."));

        var alreadyExists = await dbContext.BillingNumberingSequences.AsNoTracking()
            .AnyAsync(s => s.DocumentType == request.DocumentType && s.FiscalYearId == request.FiscalYearId, cancellationToken);

        if (alreadyExists)
            return Result.Failure<Guid>(Error.Conflict(
                "NumberingSequence.AlreadyExists", $"A {request.DocumentType} numbering sequence for fiscal year '{fiscalYear.Code}' already exists."));

        NumberingSequence sequence;

        try
        {
            sequence = NumberingSequence.Create(
                request.DocumentType, request.FiscalYearId, fiscalYear.StartDate.Year.ToString(), request.Prefix, request.Padding, request.StartingValue);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("NumberingSequence.Invalid", ex.Message));
        }

        await unitOfWork.Repository<NumberingSequence>().AddAsync(sequence, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(sequence.Id);
    }
}
