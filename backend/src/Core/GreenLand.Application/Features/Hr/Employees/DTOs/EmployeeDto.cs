using GreenLand.Application.Common.Services;

namespace GreenLand.Application.Features.Hr.Employees.DTOs;

public sealed record EmployeeDto(
    Guid Id,
    string EmployeeNumber,
    string FirstName,
    string LastName,
    string? MiddleName,
    string FullName,
    string? ArabicFullName,
    string? PreferredName,
    string Gender,
    DateOnly DateOfBirth,
    string? Nationality,
    string? NationalId,
    string? PassportNumber,
    string? MaritalStatus,
    string? PhoneNumber,
    string? MobileNumber,
    string? PersonalEmail,
    string? WorkEmail,
    string? AddressLine,
    string? City,
    string? Country,
    DateOnly HireDate,
    DateOnly OriginalHireDate,
    string EmployeeType,
    string EmploymentStatus,
    Guid CurrentPositionId,
    string CurrentPositionCode,
    string CurrentJobName,
    Guid? CurrentManagerId,
    string? CurrentManagerName,
    decimal Fte,
    bool IsActive,
    Guid? RehireOfEmployeeId,
    DateTimeOffset CreatedAt,
    string? BankName = null,
    string? BankAccountNumber = null,
    string? Iban = null,
    Guid? AppUserId = null)
{
    /// <summary>Permission required to view or edit unmasked National ID, Passport Number, Bank Account
    /// Number, and IBAN (spec §176/§124) -- a separate tier from the blanket <c>hr:employees:read</c>/
    /// <c>hr:employees:write</c> this DTO's queries and the banking-info command are otherwise gated on, the
    /// same "own permission tier for a sensitive sub-area" precedent <c>hr:salary-structures:read</c> already
    /// established for compensation data. One tier covers all four fields, not one code per field -- the same
    /// granularity <c>hr:salary-structures:read</c> uses for the whole compensation summary.</summary>
    public const string PiiPermissionCode = "hr:employees:pii:read";

    /// <summary>Returns a copy with National ID/Passport Number/Bank Account Number/IBAN masked (spec §176) --
    /// applied after the query already ran, since EF Core cannot translate <see cref="SensitiveDataMasker"/>
    /// into SQL. Bank name is left as-is: it identifies the bank, not the account holder, so it isn't sensitive
    /// the way an account number is.</summary>
    public EmployeeDto WithPiiMasked() => this with
    {
        NationalId = SensitiveDataMasker.MaskExceptLast(NationalId),
        PassportNumber = SensitiveDataMasker.MaskExceptLast(PassportNumber),
        BankAccountNumber = SensitiveDataMasker.MaskExceptLast(BankAccountNumber),
        Iban = SensitiveDataMasker.MaskExceptLast(Iban)
    };
}
