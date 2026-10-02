using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Numbering.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Numbering.Queries.ListNumberingSequences;

public sealed class ListNumberingSequencesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListNumberingSequencesQuery, Result<IReadOnlyList<NumberingSequenceDto>>>
{
    public async Task<Result<IReadOnlyList<NumberingSequenceDto>>> Handle(ListNumberingSequencesQuery request, CancellationToken cancellationToken)
    {
        var sequences = await dbContext.BillingNumberingSequences.AsNoTracking()
            .OrderByDescending(s => s.YearLabel).ThenBy(s => s.DocumentType)
            .Select(s => new NumberingSequenceDto(s.Id, s.DocumentType, s.FiscalYearId, s.YearLabel, s.Prefix, s.NextValue, s.Padding, s.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<NumberingSequenceDto>>(sequences);
    }
}
