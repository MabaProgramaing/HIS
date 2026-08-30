using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.Commands.CreateContract;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.BulkImport;

/// <summary>Maps one CSV row to a real <see cref="CreateContractCommand"/> -- resolves the CSV's
/// human-readable employee number and position code into the GUIDs the command needs; every other rule
/// (unique contract number, date ordering, non-negative amounts) is still enforced by the real command.</summary>
public static class ContractBulkImportRowMapper
{
    public static async Task<Result<CreateContractCommand>> MapRowAsync(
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
                return Result.Failure<CreateContractCommand>(Error.Validation(
                    "BulkImport.UnknownEmployee", $"No employee found with employee number '{employeeNumber}'."));
            }

            var positionCode = CsvRowParser.GetRequired(row, "PositionCode");
            var positionId = await dbContext.Positions.AsNoTracking()
                .Where(p => p.Code == positionCode)
                .Select(p => (Guid?)p.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (positionId is null)
                return Result.Failure<CreateContractCommand>(Error.Validation("BulkImport.UnknownPosition", $"No position found with code '{positionCode}'."));

            var command = new CreateContractCommand(
                ContractNumber: CsvRowParser.GetRequired(row, "ContractNumber"),
                EmployeeId: employeeId.Value,
                PositionId: positionId.Value,
                ContractType: CsvRowParser.ParseRequiredEnum<ContractType>(row, "ContractType"),
                StartDate: CsvRowParser.ParseRequiredDate(row, "StartDate"),
                EndDate: CsvRowParser.ParseOptionalDate(row, "EndDate"),
                ProbationMonths: CsvRowParser.ParseOptionalInt(row, "ProbationMonths"),
                NoticePeriodDays: CsvRowParser.ParseOptionalInt(row, "NoticePeriodDays"),
                BaseSalary: CsvRowParser.ParseOptionalDecimal(row, "BaseSalary"),
                AllowancesTotal: CsvRowParser.ParseOptionalDecimal(row, "AllowancesTotal"),
                WorkHoursPerWeek: CsvRowParser.ParseOptionalDecimal(row, "WorkHoursPerWeek"),
                Clauses: CsvRowParser.GetOptional(row, "Clauses"),
                Currency: CsvRowParser.GetOptional(row, "Currency"));

            return Result.Success(command);
        }
        catch (CsvRowParsingException ex)
        {
            return Result.Failure<CreateContractCommand>(Error.Validation("BulkImport.InvalidRow", ex.Message));
        }
    }
}
