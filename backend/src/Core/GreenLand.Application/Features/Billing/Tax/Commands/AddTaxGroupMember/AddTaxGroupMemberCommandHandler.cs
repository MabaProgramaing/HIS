using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Tax.Commands.AddTaxGroupMember;

public sealed class AddTaxGroupMemberCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AddTaxGroupMemberCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddTaxGroupMemberCommand request, CancellationToken cancellationToken)
    {
        var group = await dbContext.TaxGroups.Include(g => g.Members).FirstOrDefaultAsync(g => g.Id == request.TaxGroupId, cancellationToken);

        if (group is null)
            return Result.Failure<Guid>(Error.NotFound("TaxGroup.NotFound", $"Tax group '{request.TaxGroupId}' was not found."));

        var taxCode = await dbContext.TaxCodes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.TaxCodeId, cancellationToken);

        if (taxCode is null || !taxCode.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "TaxGroup.InvalidTaxCode", $"Tax code must exist and be active (was {(taxCode is null ? "not found" : taxCode.Code)})."));

        TaxGroupMember member;

        try
        {
            member = group.AddMember(request.TaxCodeId, request.IsCompound);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("TaxGroup.DuplicateMember", ex.Message));
        }

        unitOfWork.Repository<TaxGroup>().Update(group);

        // EF infers a newly-added child of an already-tracked, pre-existing parent as Modified rather
        // than Added -- see AddBudgetLineCommandHandler's identical line.
        dbContext.TaxGroupMembers.Add(member);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(member.Id);
    }
}
