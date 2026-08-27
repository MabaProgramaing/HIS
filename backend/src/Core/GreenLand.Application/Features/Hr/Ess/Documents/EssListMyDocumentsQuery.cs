using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;
using GreenLand.Application.Features.Hr.Documents.Queries.ListEmployeeDocuments;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Documents;

public sealed record EssListMyDocumentsQuery(DocumentType? DocumentType = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<EmployeeDocumentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyDocumentsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyDocumentsQuery, Result<PagedResult<EmployeeDocumentDto>>>
{
    public async Task<Result<PagedResult<EmployeeDocumentDto>>> Handle(EssListMyDocumentsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<EmployeeDocumentDto>>(employeeResult.FirstError);

        var query = new ListEmployeeDocumentsQuery(
            employeeResult.Value.Id, request.DocumentType, true, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListEmployeeDocumentsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
