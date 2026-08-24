using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveBalances;
using GreenLand.Application.Features.Hr.Payslips.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Payslips.Commands.AddManualPayslipLine;

public sealed class AddManualPayslipLineCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AddManualPayslipLineCommand, Result>
{
    public async Task<Result> Handle(AddManualPayslipLineCommand request, CancellationToken cancellationToken)
    {
        var payslipRepository = unitOfWork.Repository<Payslip>();
        var payslip = await payslipRepository.GetByIdAsync(request.PayslipId, cancellationToken);

        if (payslip is null)
            return Result.Failure(Error.NotFound("Payslip.NotFound", $"Payslip '{request.PayslipId}' was not found."));

        if (payslip.Status != PayslipStatus.Calculated)
            return Result.Failure(Error.Conflict("Payslip.NotEditable", "Only a calculated (not yet locked) payslip can have a manual line added."));

        var component = await unitOfWork.Repository<PayrollComponent>().GetByIdAsync(request.PayrollComponentId, cancellationToken);

        if (component is null)
            return Result.Failure(Error.NotFound("PayrollComponent.NotFound", $"Payroll component '{request.PayrollComponentId}' was not found."));

        if (component.SourceEventType == PayrollSourceEventType.LeaveEncashment)
        {
            if (request.LeaveTypeId is null || request.EncashedDays is null || request.EncashedDays <= 0)
                return Result.Failure(Error.Validation("Payslip.EncashmentDetailsRequired", "A leave type and a positive encashed-days count are required for a Leave Encashment line."));

            var leaveType = await unitOfWork.Repository<LeaveType>().GetByIdAsync(request.LeaveTypeId.Value, cancellationToken);

            if (leaveType is null)
                return Result.Failure(Error.NotFound("LeaveType.NotFound", $"Leave type '{request.LeaveTypeId}' was not found."));

            var run = await unitOfWork.Repository<PayrollRun>().GetByIdAsync(payslip.PayrollRunId, cancellationToken);
            var policyYear = run!.PayPeriodEnd.Year;

            var (balance, isNew) = await LeaveLedgerPoster.GetOrCreateBalanceAsync(unitOfWork, payslip.EmployeeId, request.LeaveTypeId.Value, policyYear, cancellationToken);

            if (balance.RemainingBalance < request.EncashedDays)
                return Result.Failure(Error.Conflict("Payslip.InsufficientLeaveBalance", "The employee does not have enough remaining leave balance to encash this many days."));

            await LeaveLedgerPoster.PostAsync(
                unitOfWork, balance, isNew, LeaveLedgerEntryType.Encashment, request.EncashedDays.Value, DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime),
                "Payslip", payslip.Id, $"Encashed via payroll run {payslip.PayrollRunId}.", cancellationToken);
        }

        var line = PayslipLine.Create(payslip.Id, component.Id, component.Code, component.Name, component.ComponentType, request.Amount);
        await unitOfWork.Repository<PayslipLine>().AddAsync(line, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var allLines = await unitOfWork.Repository<PayslipLine>().ListAsync(new PayslipLinesByPayslipSpec(payslip.Id), cancellationToken);

        var gross = allLines.Where(l => l.ComponentType == PayrollComponentType.Earning).Sum(l => l.Amount);
        var deductions = allLines.Where(l => l.ComponentType == PayrollComponentType.Deduction).Sum(l => l.Amount);
        var employerContributions = allLines.Where(l => l.ComponentType == PayrollComponentType.EmployerContribution).Sum(l => l.Amount);

        payslip.Recalculate(gross, deductions, employerContributions);
        payslipRepository.Update(payslip);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
