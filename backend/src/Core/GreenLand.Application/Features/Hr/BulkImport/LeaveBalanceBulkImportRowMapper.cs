using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveBalances.Commands.SetOpeningLeaveBalance;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.BulkImport;

/// <summary>Maps one CSV row to a real <see cref="SetOpeningLeaveBalanceCommand"/> -- resolves the CSV's
/// human-readable employee number and leave type code into the GUIDs the command needs; every other rule
/// (no pre-existing balance for this employee/type/year, non-negative amount) is still enforced by the real
/// command, not duplicated here.</summary>
public static class LeaveBalanceBulkImportRowMapper
{
    public static async Task<Result<SetOpeningLeaveBalanceCommand>> MapRowAsync(
        IApplicationDbContext dbContext, IReadOnlyDictionary<string, string> row, CancellationToken cancellationToken)
    {
        try
        {
            var employeeNumber = CsvRowParser.GetRequired(row, "EmployeeNumber");
            var employeeId = await dbContext.Employees.AsNoTracking()
                .Where(e => e.EmployeeNumber == employeeNumber)
                .Select(e => (Guid?)e.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (employeeId is null)
            {
                return Result.Failure<SetOpeningLeaveBalanceCommand>(Error.Validation(
                    "BulkImport.UnknownEmployee", $"No employee found with employee number '{employeeNumber}'."));
            }

            var leaveTypeCode = CsvRowParser.GetRequired(row, "LeaveTypeCode");
            var leaveTypeId = await dbContext.LeaveTypes.AsNoTracking()
                .Where(t => t.Code == leaveTypeCode)
                .Select(t => (Guid?)t.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (leaveTypeId is null)
            {
                return Result.Failure<SetOpeningLeaveBalanceCommand>(Error.Validation(
                    "BulkImport.UnknownLeaveType", $"No leave type found with code '{leaveTypeCode}'."));
            }

            var command = new SetOpeningLeaveBalanceCommand(
                EmployeeId: employeeId.Value,
                LeaveTypeId: leaveTypeId.Value,
                PolicyYear: CsvRowParser.ParseRequiredInt(row, "PolicyYear"),
                OpeningBalance: CsvRowParser.ParseRequiredDecimal(row, "OpeningBalance"),
                EffectiveDate: CsvRowParser.ParseRequiredDate(row, "EffectiveDate"),
                Notes: CsvRowParser.GetOptional(row, "Notes"));

            return Result.Success(command);
        }
        catch (CsvRowParsingException ex)
        {
            return Result.Failure<SetOpeningLeaveBalanceCommand>(Error.Validation("BulkImport.InvalidRow", ex.Message));
        }
    }
}
