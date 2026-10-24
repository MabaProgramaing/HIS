using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.AppUsers.Queries.GetAppUserById;

public sealed class GetAppUserByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetAppUserByIdQuery, Result<AppUserDto>>
{
    public async Task<Result<AppUserDto>> Handle(GetAppUserByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.AppUsers
            .AsNoTracking()
            .Where(u => u.Id == request.Id)
            .Select(u => new AppUserDto(
                u.Id,
                u.Username,
                u.Name.FirstName,
                u.Name.LastName,
                u.ContactInfo.Email,
                u.ContactInfo.PhoneNumber,
                u.IsActive,
                u.CreatedAt,
                u.Roles.Select(r => r.Name).ToList(),
                u.IsDeleted,
                u.DeletedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<AppUserDto>(Error.NotFound("AppUser.NotFound", $"App user '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
