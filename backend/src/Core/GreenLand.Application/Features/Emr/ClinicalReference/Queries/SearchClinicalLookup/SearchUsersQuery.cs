using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalReference.Queries.SearchClinicalLookup;

/// <summary>
/// The clinician directory lookup (spec §80). A surgeon or consultant was typed as a raw user id
/// everywhere -- which is not a workflow, it is a transcription error waiting for a patient. This
/// serves the same autocomplete shape every clinical lookup already uses, so picking a person works
/// exactly like picking a diagnosis. Gated by the broadest clinical permission rather than an admin
/// one: choosing a colleague is clinical work, not user administration.
/// </summary>
public sealed record SearchUsersQuery(string? Search, int Limit)
    : IQuery<Result<IReadOnlyList<ClinicalLookupItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:patients:read";
}

public sealed class SearchUsersQueryValidator : AbstractValidator<SearchUsersQuery>
{
    public SearchUsersQueryValidator()
    {
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}

public sealed class SearchUsersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SearchUsersQuery, Result<IReadOnlyList<ClinicalLookupItemDto>>>
{
    public async Task<Result<IReadOnlyList<ClinicalLookupItemDto>>> Handle(
        SearchUsersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AppUsers.AsNoTracking().Where(u => u.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(u =>
                u.Username.ToLower().Contains(term)
                || u.Name.FirstName.ToLower().Contains(term)
                || u.Name.LastName.ToLower().Contains(term));
        }

        var users = await query
            .OrderBy(u => u.Name.LastName)
            .ThenBy(u => u.Name.FirstName)
            .Take(request.Limit)
            .Select(u => new ClinicalLookupItemDto(
                u.Id,
                u.Username,
                (u.Name.FirstName + " " + u.Name.LastName).Trim(),
                null,
                u.Username))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ClinicalLookupItemDto>>(users);
    }
}
