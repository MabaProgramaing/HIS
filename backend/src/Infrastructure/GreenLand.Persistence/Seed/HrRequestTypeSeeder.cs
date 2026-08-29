using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// Seeds spec §15.3's own 14 named "Request Type Registry" categories, bilingual. Idempotent per code
/// (an existing row is never overwritten) -- HR can rename/deactivate/extend from the admin screen
/// afterward, this just guarantees the catalog isn't empty on a fresh deployment.
/// </summary>
public static class HrRequestTypeSeeder
{
    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var requestTypes = new (string Code, string NameEn, string NameAr, HrRequestInitiator Initiator, bool RequiresAttachment)[]
        {
            ("LEAVE", "Leave Request", "طلب إجازة", HrRequestInitiator.Employee, false),
            ("ATTENDANCE-CORRECTION", "Attendance Correction / Missing Punch", "تصحيح حضور / بصمة مفقودة", HrRequestInitiator.Employee, false),
            ("SHIFT-SWAP", "Shift Change / Swap", "تبديل / تغيير مناوبة", HrRequestInitiator.Employee, false),
            ("OVERTIME", "Overtime / Extra Duty", "عمل إضافي", HrRequestInitiator.Employee, false),
            ("CERTIFICATE", "Salary / Employment / Experience Certificate", "شهادة راتب / عمل / خبرة", HrRequestInitiator.Employee, false),
            ("EMPLOYEE-DATA-CHANGE", "Employee Data Change", "تغيير بيانات الموظف", HrRequestInitiator.Employee, false),
            ("BANK-ACCOUNT-CHANGE", "Bank Account Change", "تغيير الحساب البنكي", HrRequestInitiator.Employee, true),
            ("BENEFIT", "Allowance / Benefit Request", "طلب بدل / ميزة", HrRequestInitiator.Employee, false),
            ("LOAN-ADVANCE", "Salary Advance / Loan Request", "طلب سلفة / قرض", HrRequestInitiator.Employee, false),
            ("TRAINING", "Training / Conference Request", "طلب تدريب / مؤتمر", HrRequestInitiator.Employee, false),
            ("TRANSFER-SECONDMENT", "Transfer / Secondment Request", "طلب نقل / إعارة", HrRequestInitiator.Employee, false),
            ("PROMOTION", "Promotion / Position Change Request", "طلب ترقية / تغيير منصب", HrRequestInitiator.Manager, false),
            ("RESIGNATION", "Resignation", "استقالة", HrRequestInitiator.Employee, false),
            ("OTHER", "Other Policy-Defined HR Service Request", "طلب خدمة موارد بشرية أخرى", HrRequestInitiator.Employee, false),
        };

        foreach (var (code, nameEn, nameAr, initiator, requiresAttachment) in requestTypes)
        {
            var exists = await dbContext.HrRequestTypes.AnyAsync(t => t.Code == code, cancellationToken);

            if (!exists)
            {
                dbContext.HrRequestTypes.Add(HrRequestType.Create(code, nameEn, initiator, requiresAttachment, nameAr));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
