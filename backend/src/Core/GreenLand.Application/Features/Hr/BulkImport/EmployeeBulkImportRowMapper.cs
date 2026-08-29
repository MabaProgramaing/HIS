using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.Commands.HireEmployee;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.BulkImport;

/// <summary>Maps one CSV row to a real <see cref="HireEmployeeCommand"/> -- every field this command
/// validates (name/gender/dates/Fte/etc.) is still enforced exactly as a single-record hire would enforce
/// it, since the mapped command is dispatched through the real MediatR pipeline, not a shortcut. The only
/// work this mapper does is resolving the CSV's human-readable identifiers (a position code, a manager's
/// employee number) into the GUIDs the command needs.</summary>
public static class EmployeeBulkImportRowMapper
{
    public static async Task<Result<HireEmployeeCommand>> MapRowAsync(
        IApplicationDbContext dbContext, IReadOnlyDictionary<string, string> row, CancellationToken cancellationToken)
    {
        try
        {
            var positionCode = CsvRowParser.GetRequired(row, "PositionCode");
            var positionId = await dbContext.Positions.AsNoTracking()
                .Where(p => p.Code == positionCode)
                .Select(p => (Guid?)p.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (positionId is null)
                return Result.Failure<HireEmployeeCommand>(Error.Validation("BulkImport.UnknownPosition", $"No position found with code '{positionCode}'."));

            Guid? managerId = null;
            var managerEmployeeNumber = CsvRowParser.GetOptional(row, "ManagerEmployeeNumber");

            if (managerEmployeeNumber is not null)
            {
                managerId = await dbContext.Employees.AsNoTracking()
                    .Where(e => e.EmployeeNumber == managerEmployeeNumber)
                    .Select(e => (Guid?)e.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (managerId is null)
                {
                    return Result.Failure<HireEmployeeCommand>(Error.Validation(
                        "BulkImport.UnknownManager", $"No employee found with employee number '{managerEmployeeNumber}'."));
                }
            }

            var command = new HireEmployeeCommand(
                EmployeeNumber: CsvRowParser.GetOptional(row, "EmployeeNumber"),
                FirstName: CsvRowParser.GetRequired(row, "FirstName"),
                LastName: CsvRowParser.GetRequired(row, "LastName"),
                MiddleName: CsvRowParser.GetOptional(row, "MiddleName"),
                Gender: CsvRowParser.ParseRequiredEnum<Gender>(row, "Gender"),
                DateOfBirth: CsvRowParser.ParseRequiredDate(row, "DateOfBirth"),
                HireDate: CsvRowParser.ParseRequiredDate(row, "HireDate"),
                EmployeeType: CsvRowParser.ParseRequiredEnum<EmployeeType>(row, "EmployeeType"),
                PositionId: positionId.Value,
                Fte: CsvRowParser.ParseRequiredDecimal(row, "Fte"),
                ManagerId: managerId,
                ArabicFullName: CsvRowParser.GetOptional(row, "ArabicFullName"),
                PreferredName: CsvRowParser.GetOptional(row, "PreferredName"),
                Nationality: CsvRowParser.GetOptional(row, "Nationality"),
                NationalId: CsvRowParser.GetOptional(row, "NationalId"),
                PassportNumber: CsvRowParser.GetOptional(row, "PassportNumber"),
                MaritalStatus: CsvRowParser.GetOptional(row, "MaritalStatus"),
                PhoneNumber: CsvRowParser.GetOptional(row, "PhoneNumber"),
                MobileNumber: CsvRowParser.GetOptional(row, "MobileNumber"),
                PersonalEmail: CsvRowParser.GetOptional(row, "PersonalEmail"),
                WorkEmail: CsvRowParser.GetOptional(row, "WorkEmail"),
                AddressLine: CsvRowParser.GetOptional(row, "AddressLine"),
                City: CsvRowParser.GetOptional(row, "City"),
                Country: CsvRowParser.GetOptional(row, "Country"));

            return Result.Success(command);
        }
        catch (CsvRowParsingException ex)
        {
            return Result.Failure<HireEmployeeCommand>(Error.Validation("BulkImport.InvalidRow", ex.Message));
        }
    }
}
