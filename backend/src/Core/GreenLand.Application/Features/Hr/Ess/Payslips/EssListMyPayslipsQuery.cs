using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Payslips.DTOs;
using GreenLand.Application.Features.Hr.Payslips.Queries.ListPayslips;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Payslips;

public sealed record EssListMyPayslipsQuery(Guid? PayrollRunId = null) : IQuery<Result<IReadOnlyList<PayslipDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyPayslipsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyPayslipsQuery, Result<IReadOnlyList<PayslipDto>>>
{
    public async Task<Result<IReadOnlyList<PayslipDto>>> Handle(EssListMyPayslipsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<IReadOnlyList<PayslipDto>>(employeeResult.FirstError);

        var query = new ListPayslipsQuery(request.PayrollRunId, employeeResult.Value.Id);

        return await new ListPayslipsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
