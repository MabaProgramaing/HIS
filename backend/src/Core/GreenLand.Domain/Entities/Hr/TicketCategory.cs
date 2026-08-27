namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §92's HR service desk ticket categories.</summary>
public enum TicketCategory
{
    PayrollIssue = 1,
    AttendanceIssue = 2,
    Leave = 3,
    Insurance = 4,
    EmploymentCertificate = 5,
    SalaryCertificate = 6,
    ContractQuestion = 7,
    BankChange = 8,
    PersonalDataUpdate = 9,
    Complaint = 10,
    Other = 11
}
