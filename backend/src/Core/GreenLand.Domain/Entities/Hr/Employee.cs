using GreenLand.Domain.Common;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// The employee master profile. Current position/manager/FTE live directly on this entity for query
/// convenience; every change to them is also recorded as a closed-and-reopened period in
/// <see cref="EmploymentAssignment"/>, so "who reported to whom, in what position, as of date X" is
/// always answerable without destroying the current-state fields (spec §8, §127).
/// </summary>
public sealed class Employee : AuditableEntity
{
    public string EmployeeNumber { get; private set; } = null!;

    public PersonName Name { get; private set; } = null!;

    public string? ArabicFullName { get; private set; }

    public string? PreferredName { get; private set; }

    public Gender Gender { get; private set; }

    public DateOnly DateOfBirth { get; private set; }

    public string? Nationality { get; private set; }

    public string? NationalId { get; private set; }

    public string? PassportNumber { get; private set; }

    public string? MaritalStatus { get; private set; }

    public string? PhoneNumber { get; private set; }

    public string? MobileNumber { get; private set; }

    public string? PersonalEmail { get; private set; }

    public string? WorkEmail { get; private set; }

    public string? AddressLine { get; private set; }

    public string? City { get; private set; }

    public string? Country { get; private set; }

    public string? BankName { get; private set; }

    public string? BankAccountNumber { get; private set; }

    public string? Iban { get; private set; }

    public DateOnly HireDate { get; private set; }

    public DateOnly OriginalHireDate { get; private set; }

    public EmployeeType EmployeeType { get; private set; }

    public EmploymentStatus EmploymentStatus { get; private set; }

    public Guid CurrentPositionId { get; private set; }

    public Guid? CurrentManagerId { get; private set; }

    /// <summary>The employee's AppUser login identity, when they have one. See <see cref="LinkAppUser"/>.</summary>
    public Guid? AppUserId { get; private set; }

    public decimal Fte { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>
    /// The Identity <c>AppUser</c> this employee logs in as, when one has been provisioned/linked
    /// (spec §96 Access Management). Null for employees with no self-service account -- a normal,
    /// expected state, not an error. Set only via <see cref="LinkUserAccount"/>/<see cref="UnlinkUserAccount"/>
    /// so every ESS/MSS handler can resolve "which employee is the caller" without ever trusting a
    /// client-supplied employeeId.
    /// </summary>
    public Guid? UserId { get; private set; }

    /// <summary>
    /// Set only via <see cref="Create"/>'s <c>rehireOfEmployeeId</c> parameter, itself only ever passed by
    /// <c>RehireEmployeeCommand</c> (spec §186) -- points at the previous (terminated) <see cref="Employee"/>
    /// row this one continues. A rehire is deliberately a brand-new row (new <see cref="Id"/>,
    /// <see cref="HireDate"/>/<see cref="OriginalHireDate"/> both reset to the new stint's start) rather than
    /// reopening the old one -- each row is a distinct legal employment period. Cross-stint continuity is
    /// this link plus the <see cref="ServiceBreak"/> row <c>RehireEmployeeCommand</c> auto-creates for the
    /// gap, not a carried-forward <see cref="OriginalHireDate"/>; see the Phase 14 roadmap note for why.
    /// </summary>
    public Guid? RehireOfEmployeeId { get; private set; }

    private Employee()
    {
    }

    public static Employee Create(
        string employeeNumber,
        PersonName name,
        Gender gender,
        DateOnly dateOfBirth,
        DateOnly hireDate,
        EmployeeType employeeType,
        Guid currentPositionId,
        decimal fte,
        Guid? currentManagerId = null,
        string? arabicFullName = null,
        string? preferredName = null,
        string? nationality = null,
        string? nationalId = null,
        string? passportNumber = null,
        string? maritalStatus = null,
        string? phoneNumber = null,
        string? mobileNumber = null,
        string? personalEmail = null,
        string? workEmail = null,
        string? addressLine = null,
        string? city = null,
        string? country = null,
        Guid? rehireOfEmployeeId = null)
    {
        if (string.IsNullOrWhiteSpace(employeeNumber))
            throw new ArgumentException("Employee number is required.", nameof(employeeNumber));

        ArgumentNullException.ThrowIfNull(name);

        if (dateOfBirth > DateOnly.FromDateTime(DateTime.UtcNow.Date))
            throw new ArgumentException("Date of birth cannot be in the future.", nameof(dateOfBirth));

        if (currentPositionId == Guid.Empty)
            throw new ArgumentException("A position is required to hire an employee.", nameof(currentPositionId));

        if (fte is <= 0 or > 1)
            throw new ArgumentException("FTE must be greater than 0 and no more than 1.", nameof(fte));

        var employee = new Employee
        {
            EmployeeNumber = employeeNumber.Trim().ToUpperInvariant(),
            Name = name,
            ArabicFullName = string.IsNullOrWhiteSpace(arabicFullName) ? null : arabicFullName.Trim(),
            PreferredName = string.IsNullOrWhiteSpace(preferredName) ? null : preferredName.Trim(),
            Gender = gender,
            DateOfBirth = dateOfBirth,
            Nationality = string.IsNullOrWhiteSpace(nationality) ? null : nationality.Trim(),
            NationalId = string.IsNullOrWhiteSpace(nationalId) ? null : nationalId.Trim(),
            PassportNumber = string.IsNullOrWhiteSpace(passportNumber) ? null : passportNumber.Trim(),
            MaritalStatus = string.IsNullOrWhiteSpace(maritalStatus) ? null : maritalStatus.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim(),
            MobileNumber = string.IsNullOrWhiteSpace(mobileNumber) ? null : mobileNumber.Trim(),
            PersonalEmail = string.IsNullOrWhiteSpace(personalEmail) ? null : personalEmail.Trim().ToLowerInvariant(),
            WorkEmail = string.IsNullOrWhiteSpace(workEmail) ? null : workEmail.Trim().ToLowerInvariant(),
            AddressLine = string.IsNullOrWhiteSpace(addressLine) ? null : addressLine.Trim(),
            City = string.IsNullOrWhiteSpace(city) ? null : city.Trim(),
            Country = string.IsNullOrWhiteSpace(country) ? null : country.Trim(),
            HireDate = hireDate,
            OriginalHireDate = hireDate,
            EmployeeType = employeeType,
            EmploymentStatus = EmploymentStatus.Active,
            CurrentPositionId = currentPositionId,
            CurrentManagerId = currentManagerId,
            Fte = fte,
            IsActive = true,
            RehireOfEmployeeId = rehireOfEmployeeId
        };

        employee.AddDomainEvent(new EmployeeCreatedDomainEvent(employee.Id, employee.EmployeeNumber, currentPositionId, hireDate));

        return employee;
    }

    public void UpdatePersonalInfo(
        PersonName name,
        Gender gender,
        DateOnly dateOfBirth,
        string? arabicFullName,
        string? preferredName,
        string? nationality,
        string? nationalId,
        string? passportNumber,
        string? maritalStatus)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (dateOfBirth > DateOnly.FromDateTime(DateTime.UtcNow.Date))
            throw new ArgumentException("Date of birth cannot be in the future.", nameof(dateOfBirth));

        Name = name;
        Gender = gender;
        DateOfBirth = dateOfBirth;
        ArabicFullName = string.IsNullOrWhiteSpace(arabicFullName) ? null : arabicFullName.Trim();
        PreferredName = string.IsNullOrWhiteSpace(preferredName) ? null : preferredName.Trim();
        Nationality = string.IsNullOrWhiteSpace(nationality) ? null : nationality.Trim();
        NationalId = string.IsNullOrWhiteSpace(nationalId) ? null : nationalId.Trim();
        PassportNumber = string.IsNullOrWhiteSpace(passportNumber) ? null : passportNumber.Trim();
        MaritalStatus = string.IsNullOrWhiteSpace(maritalStatus) ? null : maritalStatus.Trim();
    }

    public void UpdateContactInfo(
        string? phoneNumber,
        string? mobileNumber,
        string? personalEmail,
        string? workEmail,
        string? addressLine,
        string? city,
        string? country)
    {
        PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
        MobileNumber = string.IsNullOrWhiteSpace(mobileNumber) ? null : mobileNumber.Trim();
        PersonalEmail = string.IsNullOrWhiteSpace(personalEmail) ? null : personalEmail.Trim().ToLowerInvariant();
        WorkEmail = string.IsNullOrWhiteSpace(workEmail) ? null : workEmail.Trim().ToLowerInvariant();
        AddressLine = string.IsNullOrWhiteSpace(addressLine) ? null : addressLine.Trim();
        City = string.IsNullOrWhiteSpace(city) ? null : city.Trim();
        Country = string.IsNullOrWhiteSpace(country) ? null : country.Trim();
    }

    public void UpdateBankingInfo(string? bankName, string? bankAccountNumber, string? iban)
    {
        BankName = string.IsNullOrWhiteSpace(bankName) ? null : bankName.Trim();
        BankAccountNumber = string.IsNullOrWhiteSpace(bankAccountNumber) ? null : bankAccountNumber.Trim();
        Iban = string.IsNullOrWhiteSpace(iban) ? null : iban.Trim().ToUpperInvariant();
    }

    /// <summary>Moves the employee onto a new position/manager/FTE. The handler is responsible for closing the old <see cref="EmploymentAssignment"/> period, opening a new one, and updating old/new Position fill status.
    /// Raises <see cref="EmployeePositionChangedDomainEvent"/> only when the position actually changes -- a
    /// purely technical "this field changed" signal. Called directly by <c>PromoteEmployeeCommandHandler</c>;
    /// <see cref="Transfer"/> is the business-semantic wrapper <c>TransferEmployeeCommandHandler</c> uses instead.</summary>
    public void AssignTo(Guid positionId, Guid? managerId, decimal fte)
    {
        if (positionId == Guid.Empty)
            throw new ArgumentException("A position is required.", nameof(positionId));

        if (fte is <= 0 or > 1)
            throw new ArgumentException("FTE must be greater than 0 and no more than 1.", nameof(fte));

        var oldPositionId = CurrentPositionId;

        CurrentPositionId = positionId;
        CurrentManagerId = managerId;
        Fte = fte;

        if (oldPositionId != positionId)
            AddDomainEvent(new EmployeePositionChangedDomainEvent(Id, oldPositionId, positionId));
    }

    /// <summary>The business-semantic counterpart to <see cref="AssignTo"/>, used exclusively by
    /// <c>TransferEmployeeCommandHandler</c> so a real employee transfer raises <see cref="EmployeeTransferredDomainEvent"/>
    /// -- unlike a promotion (which calls <see cref="AssignTo"/> directly and never raises it) -- always,
    /// even for a transfer that only changes manager/FTE without the position value itself changing.
    /// <paramref name="changeType"/> being <see cref="AssignmentChangeType.Secondment"/> also flips
    /// <see cref="EmploymentStatus"/> to <see cref="EmploymentStatus.Seconded"/> (P1 gap-analysis finding:
    /// this classification previously had zero actual effect on the employee's real status); any other
    /// change type reverts a currently-<see cref="EmploymentStatus.Seconded"/> employee back to
    /// <see cref="EmploymentStatus.Active"/>, since a new non-secondment transfer means the secondment
    /// ended. Never touches any other status (a suspended or on-leave employee being transferred keeps
    /// that status) -- only the Active/Seconded pair toggles here.</summary>
    public void Transfer(Guid positionId, Guid? managerId, decimal fte, AssignmentChangeType? changeType = null)
    {
        var oldPositionId = CurrentPositionId;
        var oldManagerId = CurrentManagerId;

        AssignTo(positionId, managerId, fte);

        if (changeType == AssignmentChangeType.Secondment && EmploymentStatus != EmploymentStatus.Seconded)
            EmploymentStatus = EmploymentStatus.Seconded;
        else if (changeType != AssignmentChangeType.Secondment && EmploymentStatus == EmploymentStatus.Seconded)
            EmploymentStatus = EmploymentStatus.Active;

        AddDomainEvent(new EmployeeTransferredDomainEvent(Id, oldPositionId, positionId, oldManagerId, managerId));
    }

    /// <summary>Raises <see cref="EmployeeTerminatedDomainEvent"/> on the transition that actually lands
    /// on one of the three "left for good" statuses (<see cref="EmploymentStatus.Terminated"/>,
    /// <see cref="EmploymentStatus.Retired"/>, <see cref="EmploymentStatus.Deceased"/> -- downstream
    /// systems (Identity/EMR, via <c>EmployeeTerminatedIntegrationEventHandler</c>) only care "this
    /// employee is no longer actively employed here," not the specific reason) from a status outside that
    /// set -- never on a no-op re-set already within it, and never on any other transition.</summary>
    public void ChangeStatus(EmploymentStatus status)
    {
        var previousStatus = EmploymentStatus;
        EmploymentStatus = status;

        var wasDeparted = previousStatus is EmploymentStatus.Terminated or EmploymentStatus.Retired or EmploymentStatus.Deceased;
        var isDeparted = status is EmploymentStatus.Terminated or EmploymentStatus.Retired or EmploymentStatus.Deceased;

        if (!wasDeparted && isDeparted)
            AddDomainEvent(new EmployeeTerminatedDomainEvent(Id, previousStatus));
    }

    /// <summary>
    /// Links this employee to their login identity. Optional by design — not every HR record has a
    /// system account — but organizational workflow routing (e.g. direct-manager approvals) can only
    /// reach managers whose employee records carry this link.
    /// <para>
    /// Writes <see cref="UserId"/> as well, and goes through the same guard
    /// <see cref="LinkUserAccount"/> applies. The two fields answer the same question -- which login
    /// is this employee -- and were drifting apart: this method used to set only
    /// <see cref="AppUserId"/>, while <c>ICurrentEmployeeResolver</c> (and therefore every ESS and
    /// MSS endpoint) reads only <see cref="UserId"/>. An employee linked here was left unable to use
    /// self-service at all, and worse, the two could point at different accounts -- which matters
    /// beyond self-service, because the payroll segregation-of-duties check ("you cannot approve a
    /// run you created") compares <see cref="AppUserId"/> while the caller's identity everywhere
    /// else comes from <see cref="UserId"/>.
    /// </para>
    /// </summary>
    public void LinkAppUser(Guid? appUserId)
    {
        if (appUserId is { } id)
            LinkUserAccount(id);
        else if (UserId is not null)
            UnlinkUserAccount();

        AppUserId = appUserId;
    }

    /// <summary>Raises <see cref="EmployeeActivatedDomainEvent"/> only when this actually flips
    /// <see cref="IsActive"/> from false to true -- a no-op re-activate stays silent.</summary>
    public void Activate()
    {
        var wasActive = IsActive;
        IsActive = true;

        if (!wasActive)
            AddDomainEvent(new EmployeeActivatedDomainEvent(Id));
    }

    public void Deactivate() => IsActive = false;

    /// <summary>Flips a freshly-created employee to <see cref="EmploymentStatus.PreHire"/> and
    /// <see cref="IsActive"/> false -- called by <c>HireEmployeeCommandHandler</c> only when
    /// <see cref="HireDate"/> is still in the future, so a future-dated hire is never treated as an
    /// immediately-live employee (P1 gap-analysis finding: "no mandatory-onboarding-gate before employee
    /// activation" -- <see cref="Create"/> itself always defaulted to Active/true regardless of hire
    /// timing). A same-day-or-past hire is unaffected and keeps the original Active/true default exactly,
    /// so this changes behavior only for the specific edge case that was previously undefined, not for
    /// every existing hire.</summary>
    public void MarkAsPreHire()
    {
        EmploymentStatus = EmploymentStatus.PreHire;
        IsActive = false;
    }

    /// <summary>The one real transition out of <see cref="EmploymentStatus.PreHire"/> -- called once the
    /// hire date arrives, after the caller's own mandatory-onboarding gate has already cleared (this
    /// method itself has no onboarding awareness; see <c>EmployeeActivationGate</c>, the shared helper
    /// both <c>SetEmployeeActiveCommandHandler</c> and the daily pre-hire activation job call before
    /// reaching here). Reuses <see cref="Activate"/> for the actual flip plus its domain event, then also
    /// lands the status on <see cref="EmploymentStatus.Active"/> since PreHire is not a real working status.</summary>
    public void ActivateFromPreHire()
    {
        if (EmploymentStatus != EmploymentStatus.PreHire)
            throw new InvalidOperationException("Only a pre-hire employee can be activated this way.");

        Activate();
        EmploymentStatus = EmploymentStatus.Active;
    }

    /// <summary>Links this employee to an Identity user account. Refuses to relink an employee already linked to a different account -- unlink first.</summary>
    public void LinkUserAccount(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("User is required.", nameof(userId));

        if (UserId is { } existing && existing != userId)
            throw new InvalidOperationException("This employee is already linked to a different user account. Unlink it first.");

        UserId = userId;
        // Kept in step with UserId: the two name the same login, and readers are split between them.
        AppUserId = userId;
    }

    public void UnlinkUserAccount()
    {
        if (UserId is null)
            throw new InvalidOperationException("This employee has no linked user account.");

        UserId = null;
        AppUserId = null;
    }
}
