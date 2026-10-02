using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Reports;

// ---- Catalogue -------------------------------------------------------------------------------

/// <summary>
/// One report the hub lists (HIS-069): what it is called in both languages, where it lives, what it
/// needs, and which of the three actions it supports -- run (a navigation), export (a list endpoint
/// that answers <c>?format=csv</c>), print (the page under the shell's print stylesheet).
/// </summary>
/// <param name="Route">Absolute app route (<c>/inventory/stock-overview</c>).</param>
/// <param name="ExportPath">The API list path behind the page when it exports (<c>/inventory/items</c>); null when the report has no CSV.</param>
public sealed record ReportDescriptorDto(
    string Key,
    string Module,
    string Area,
    string TitleEn,
    string TitleAr,
    string DescriptionEn,
    string DescriptionAr,
    string Route,
    string? ExportPath,
    string PermissionCode,
    bool SupportsPrint);

/// <summary>
/// The catalogue itself: static, because a report is code, not data. Filtered per caller by permission.
///
/// <para>
/// <b>Where a descriptor has an <c>ExportPath</c>, its <c>PermissionCode</c> must be the code the query
/// behind that path enforces</b> (HIS-227). The catalogue decides what a user SEES; the query decides what a
/// user can GET, and for four of the eight exports the two used to disagree -- so the hub was not an
/// inventory of what anyone could extract. <c>ReportCatalogExportPermissionTests</c> holds them together, and
/// the query side is authoritative: a disagreement is fixed by changing the descriptor, never by widening the
/// query. The code is also read by <c>SaveReportFilterCommandHandler</c>, so it gates saving a filter too.
/// </para>
/// </summary>
public static class ReportCatalog
{
    public static readonly IReadOnlyList<ReportDescriptorDto> All =
    [
        // Inventory · stock
        new("inventory.stock-overview", "inventory", "stock", "Stock overview", "نظرة عامة على المخزون",
            "On-hand quantities by item, warehouse and status.", "الكميات المتوفرة حسب الصنف والمستودع والحالة.",
            "/inventory/stock-overview", null, "inventory:ledger:read", true),
        new("inventory.warehouse-shortages", "inventory", "stock", "Warehouse shortages", "نقص المستودعات",
            "Items at or below their reorder point, with supplier fill rates.", "الأصناف عند نقطة إعادة الطلب أو دونها مع معدلات تلبية الموردين.",
            "/inventory/warehouse-shortages", null, "inventory:reports:read", true),
        new("inventory.expiring-stock", "inventory", "stock", "Expiring stock", "المخزون قريب الانتهاء",
            "Lots expiring within a window, by warehouse.", "الدفعات التي تنتهي خلال فترة محددة حسب المستودع.",
            "/inventory/expiring-stock", null, "inventory:reports:read", true),
        new("inventory.stock-valuation", "inventory", "stock", "Stock valuation", "تقييم المخزون",
            "What the stock is worth at cost, by item and warehouse.", "قيمة المخزون بالتكلفة حسب الصنف والمستودع.",
            "/inventory/stock-valuation", null, "inventory:cost:view", true),
        new("inventory.ledger", "inventory", "stock", "Inventory ledger", "دفتر المخزون",
            "Every posted transaction, filterable by item and warehouse.", "كل الحركات المرحّلة مع إمكانية التصفية حسب الصنف والمستودع.",
            "/inventory/ledger", "/inventory/ledger/transactions", "inventory:ledger:read", true),
        new("inventory.issues", "inventory", "stock", "Issues", "الصرف",
            "Stock issued out to consumption, by item and destination.", "المخزون المصروف للاستهلاك حسب الصنف والوجهة.",
            "/inventory/issues", "/inventory/ledger/issues", "inventory:issues:read", true),
        new("inventory.consumption", "inventory", "stock", "Consumption report", "تقرير الاستهلاك",
            "Consumption by department and period.", "الاستهلاك حسب القسم والفترة.",
            "/inventory/consumption-report", null, "inventory:reports:read", true),
        new("inventory.replenishment", "inventory", "stock", "Replenishment", "إعادة التزويد",
            "Days of cover and suggested orders per warehouse.", "أيام التغطية والطلبات المقترحة لكل مستودع.",
            "/inventory/replenishment", null, "inventory:reports:read", true),
        new("inventory.classification", "inventory", "stock", "ABC classification", "تصنيف ABC",
            "Items ranked by consumption value.", "الأصناف مرتبة حسب قيمة الاستهلاك.",
            "/inventory/classification", null, "inventory:reports:read", true),
        // Inventory · documents
        new("inventory.items", "inventory", "master-data", "Item master", "دليل الأصناف",
            "The item catalogue with identifiers and tracking flags.", "دليل الأصناف مع المعرّفات وأعلام التتبع.",
            "/inventory/items", "/inventory/items", "inventory:items:read", true),
        new("inventory.purchase-orders", "inventory", "procurement", "Purchase orders", "أوامر الشراء",
            "Orders by status, supplier and warehouse.", "الأوامر حسب الحالة والمورد والمستودع.",
            "/inventory/purchase-orders", "/inventory/purchase-orders", "inventory:purchase-orders:read", true),
        new("inventory.goods-receipts", "inventory", "procurement", "Goods receipts", "استلامات البضائع",
            "Receipts against orders, with discrepancies.", "الاستلامات مقابل الأوامر مع الفروقات.",
            "/inventory/goods-receipts", "/inventory/goods-receipts", "inventory:goods-receipts:read", true),
        new("inventory.supplier-scorecards", "inventory", "procurement", "Supplier scorecards", "بطاقات أداء الموردين",
            "On-time and in-full delivery per supplier.", "التسليم في الوقت وبالكامل لكل مورد.",
            "/inventory/supplier-scorecards", null, "inventory:suppliers:scorecard", true),
        new("inventory.cycle-counts", "inventory", "control", "Cycle counts", "الجرد الدوري",
            "Counts and their variances.", "عمليات الجرد وفروقاتها.",
            "/inventory/cycle-counts", "/inventory/cycle-counts", "inventory:cycle-counts:read", true),
        new("inventory.adjustments", "inventory", "control", "Adjustments", "التسويات",
            "Stock adjustments and their value impact.", "تسويات المخزون وأثرها على القيمة.",
            "/inventory/adjustments", "/inventory/adjustments", "inventory:adjustments:read", true),
        new("inventory.recalls", "inventory", "control", "Recalls", "الاستدعاءات",
            "Product recalls and the lots they block.", "استدعاءات المنتجات والدفعات المحظورة.",
            "/inventory/recalls", "/inventory/recalls", "inventory:recalls:read", true),
        new("inventory.spec-reports", "inventory", "control", "Specification reports", "تقارير المواصفات",
            "The BRD's fixed report set.", "مجموعة التقارير الثابتة في متطلبات العمل.",
            "/inventory/spec-reports", null, "inventory:reports:read", true),
        new("inventory.analytics", "inventory", "analytics", "Inventory analytics", "تحليلات المخزون",
            "Consumption trends and movement by warehouse.", "اتجاهات الاستهلاك والحركة حسب المستودع.",
            "/inventory/analytics", null, "inventory:dashboard:read", true),
        // Pharmacy (plan phase 9 analytics, beside the inventory ones)
        new("pharmacy.analytics", "pharmacy", "analytics", "Pharmacy analytics", "تحليلات الصيدلية",
            "Turnaround, consumption and workload dashboards.", "لوحات زمن الإنجاز والاستهلاك وعبء العمل.",
            "/pharmacy/analytics", null, "pharmacy:analytics:read", true),
        new("pharmacy.dispense-register", "pharmacy", "dispensing", "Dispense register", "سجل الصرف",
            "Every dispensed line over a period, with lot, patient and who dispensed it.",
            "كل سطر مصروف خلال فترة، مع الدفعة والمريض ومن صرفه.",
            "/pharmacy/reports/dispense-register", null, "pharmacy:dispensing:read", true),
        new("pharmacy.narcotic-register", "pharmacy", "control", "Narcotic dispense register", "سجل صرف المواد المخدرة",
            "The dispense register narrowed to controlled medicines.",
            "سجل الصرف مقصوراً على الأدوية المراقبة.",
            "/pharmacy/reports/dispense-register?controlledOnly=true", null, "pharmacy:controlled:read", true),
        new("pharmacy.disposals", "pharmacy", "control", "Returns, waste and destruction", "المرتجعات والإتلاف",
            "What came back, what could not be reused, and what was destroyed under witness.",
            "ما عاد، وما تعذّر إعادة استخدامه، وما أُتلف بحضور شاهد.",
            "/pharmacy/reports/disposals", null, "pharmacy:returns:read", true),
        new("pharmacy.medications", "pharmacy", "catalog", "Medication master", "دليل الأدوية",
            "The medication catalogue with its dose forms, routes and control flags.",
            "دليل الأدوية بأشكاله الصيدلانية وطرق إعطائه وتصنيفاته الرقابية.",
            "/pharmacy/medications", null, "pharmacy:medications:read", true),
        new("pharmacy.formulary", "pharmacy", "catalog", "Formulary and restrictions", "دليل الوصف والقيود",
            "Formulary status and the restrictions attached to each entry.",
            "حالة الإدراج في دليل الوصف والقيود المرتبطة بكل مادة.",
            "/pharmacy/formulary", null, "pharmacy:formulary:read", true),
        new("pharmacy.stewardship", "pharmacy", "clinical", "Antimicrobial utilisation", "استخدام مضادات الميكروبات",
            "Days of therapy, restricted share and the stewardship worklist behind them.",
            "أيام العلاج ونسبة المقيّد وقائمة الترشيد التي وراءهما.",
            "/pharmacy/stewardship", null, "pharmacy:stewardship:read", true),
        new("pharmacy.compounding", "pharmacy", "clinical", "Compounding batches", "دفعات التحضير",
            "Preparations made, checked and released, by batch.",
            "التحضيرات المُعدّة والمفحوصة والمُفرج عنها حسب الدفعة.",
            "/pharmacy/compounding", null, "pharmacy:compounding:read", true),
        new("pharmacy.patient-history", "pharmacy", "clinical", "Patient medication history", "التاريخ الدوائي للمريض",
            "One patient's orders, dispenses, returns and interventions on a timeline.",
            "أوامر مريض واحد وصرفه ومرتجعاته وتدخلاته على خط زمني.",
            "/pharmacy/patient-medications", null, "pharmacy:orders:read", true),
        new("pharmacy.near-expiry", "pharmacy", "stock", "Near-expiry and quarantined stock", "المخزون قريب الانتهاء والمحجور",
            "Lots close to expiry or held, on the pharmacy's own shelves.",
            "الدفعات القريبة من الانتهاء أو المحجوزة على رفوف الصيدلية.",
            "/pharmacy/worklists/near-expiry", null, "pharmacy:stock:read", true),
        new("pharmacy.controlled-register", "pharmacy", "control", "Controlled-drug register", "سجل الأدوية المراقبة",
            "The register, reconciliations and discrepancies.", "السجل والمطابقات والفروقات.",
            "/pharmacy/controlled", null, "pharmacy:controlled:read", true),
        new("pharmacy.interventions", "pharmacy", "clinical", "Interventions", "التدخلات",
            "Clinical interventions and their acceptance.", "التدخلات السريرية ومدى قبولها.",
            "/pharmacy/interventions", null, "pharmacy:interventions:read", true),
        new("pharmacy.shortages", "pharmacy", "stock", "Medication shortages", "نواقص الأدوية",
            "Declared shortages and their alternatives.", "النواقص المعلنة وبدائلها.",
            "/pharmacy/shortages", null, "pharmacy:shortages:read", true),
        new("pharmacy.dispense-issue-reconciliation", "pharmacy", "stock", "Dispensed vs issued", "المصروف مقابل المُخرَج من المخزون",
            "Dispense lines whose Inventory issue is missing or of a different quantity.", "سطور الصرف التي يغيب إخراجها من المخزون أو تختلف كميته.",
            "/pharmacy/reports/dispense-issue-reconciliation", null, "pharmacy:dispensing:read", true),
        new("pharmacy.recalls", "pharmacy", "control", "Recall traces", "تتبع الاستدعاءات",
            "Which dispensed doses a recall reached.", "الجرعات المصروفة التي بلغها الاستدعاء.",
            "/pharmacy/recalls", null, "pharmacy:recalls:read", true),

        // EMR · the clinical worklists and boards, so the EMR's own Reports page (the Figma sidebar's
        // "Reports") is not empty. View and print only: none of them has a CSV list behind it yet, so
        // the export surface above is unchanged. Each code is the one the page's own query demands.
        new("emr.open-encounters", "emr", "activity", "Open encounters", "الزيارات المفتوحة",
            "Encounters in progress now, oldest first, by department.", "الزيارات الجارية الآن، الأقدم أولاً، حسب القسم.",
            "/emr/open-encounters", null, "emr:encounters:read", true),
        new("emr.ward-census", "emr", "activity", "Ward census", "إحصاء الأجنحة",
            "Admitted patients by ward, room and bed.", "المرضى المنوّمون حسب الجناح والغرفة والسرير.",
            "/emr/ward-board", null, "emr:adt:read", true),
        new("emr.follow-up-calendar", "emr", "activity", "Follow-up calendar", "تقويم المتابعات",
            "Follow-ups due by day, across patients.", "المتابعات المستحقة حسب اليوم لجميع المرضى.",
            "/emr/calendar", null, "emr:follow-ups:read", true),
        new("emr.critical-labs", "emr", "worklists", "Critical lab results", "نتائج المختبر الحرجة",
            "Critical results awaiting acknowledgement.", "النتائج الحرجة بانتظار الإقرار.",
            "/emr/critical-labs", null, "emr:lab-results:read", true),
        new("emr.active-alerts", "emr", "worklists", "Active clinical alerts", "التنبيهات السريرية النشطة",
            "Alerts still open across patients.", "التنبيهات التي لم تُغلق بعد لجميع المرضى.",
            "/emr/active-alerts", null, "emr:alerts:read", true),
        new("emr.medications-due", "emr", "worklists", "Medications due", "الأدوية المستحقة",
            "Doses due on the medication administration record.", "الجرعات المستحقة في سجل إعطاء الأدوية.",
            "/emr/medications-due", null, "emr:mar:read", true),
        new("emr.unsigned-notes", "emr", "worklists", "Unsigned notes", "الملاحظات غير الموقعة",
            "Clinical notes still waiting for a signature.", "الملاحظات السريرية التي تنتظر التوقيع.",
            "/emr/unsigned-notes", null, "emr:clinical-notes:read", true),
        new("emr.pending-consultations", "emr", "worklists", "Pending consultations", "الاستشارات المعلقة",
            "Consultation requests not yet answered.", "طلبات الاستشارة التي لم يُرد عليها بعد.",
            "/emr/pending-consultations", null, "emr:consultations:read", true),
        new("emr.pending-referrals", "emr", "worklists", "Pending referrals", "الإحالات المعلقة",
            "Referrals not yet completed.", "الإحالات التي لم تكتمل بعد.",
            "/emr/pending-referrals", null, "emr:referrals:read", true),
        new("emr.draft-discharge-summaries", "emr", "worklists", "Draft discharge summaries", "ملخصات الخروج المسودة",
            "Discharge summaries not yet finalised.", "ملخصات الخروج التي لم تُعتمد بعد.",
            "/emr/draft-discharge-summaries", null, "emr:discharge:read", true),
    ];

    public static ReportDescriptorDto? Find(string key) => All.FirstOrDefault(r => r.Key == key);
}

/// <summary>The catalogue for one module (or all), narrowed to what the caller may open.</summary>
public sealed record ListReportsQuery(string? Module = null) : IQuery<Result<IReadOnlyList<ReportDescriptorDto>>>, ISelfScopedRequest;

public sealed class ListReportsQueryHandler(ICurrentUserService currentUser) : IRequestHandler<ListReportsQuery, Result<IReadOnlyList<ReportDescriptorDto>>>
{
    public Task<Result<IReadOnlyList<ReportDescriptorDto>>> Handle(ListReportsQuery request, CancellationToken cancellationToken)
    {
        var module = request.Module?.Trim().ToLowerInvariant();
        var reports = ReportCatalog.All
            .Where(r => module is null || r.Module == module)
            .Where(r => currentUser.HasPermission(r.PermissionCode))
            .ToList();

        return Task.FromResult(Result.Success<IReadOnlyList<ReportDescriptorDto>>(reports));
    }
}

// ---- Saved filters ---------------------------------------------------------------------------

public sealed record SavedReportFilterDto(Guid Id, string ReportKey, string Name, string QueryString, DateTimeOffset CreatedAt);

public sealed record ListMySavedReportFiltersQuery(string? ReportKey = null) : IQuery<Result<IReadOnlyList<SavedReportFilterDto>>>, ISelfScopedRequest;

public sealed class ListMySavedReportFiltersQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<ListMySavedReportFiltersQuery, Result<IReadOnlyList<SavedReportFilterDto>>>
{
    public async Task<Result<IReadOnlyList<SavedReportFilterDto>>> Handle(ListMySavedReportFiltersQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<IReadOnlyList<SavedReportFilterDto>>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var query = dbContext.SavedReportFilters.AsNoTracking().Where(f => f.UserId == userId);
        if (!string.IsNullOrWhiteSpace(request.ReportKey))
            query = query.Where(f => f.ReportKey == request.ReportKey);

        var rows = await query
            .OrderBy(f => f.ReportKey).ThenBy(f => f.Name)
            .Select(f => new SavedReportFilterDto(f.Id, f.ReportKey, f.Name, f.QueryString, f.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SavedReportFilterDto>>(rows);
    }
}

/// <summary>Save (or, by name, replace) a filter set for a catalogued report.</summary>
public sealed record SaveReportFilterCommand(string ReportKey, string Name, string QueryString) : ICommand<Result<SavedReportFilterDto>>, ISelfScopedRequest;

public sealed class SaveReportFilterCommandValidator : AbstractValidator<SaveReportFilterCommand>
{
    public SaveReportFilterCommandValidator()
    {
        RuleFor(x => x.ReportKey).NotEmpty().MaximumLength(100).Must(k => ReportCatalog.Find(k) is not null)
            .WithMessage(x => $"'{x.ReportKey}' is not a catalogued report.");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.QueryString).NotNull().MaximumLength(2000);
    }
}

public sealed class SaveReportFilterCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<SaveReportFilterCommand, Result<SavedReportFilterDto>>
{
    public async Task<Result<SavedReportFilterDto>> Handle(SaveReportFilterCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<SavedReportFilterDto>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        if (ReportCatalog.Find(request.ReportKey) is not { } report || !currentUser.HasPermission(report.PermissionCode))
            return Result.Failure<SavedReportFilterDto>(Error.NotFound("Report.NotFound", "The report does not exist."));

        var name = request.Name.Trim();
        var existing = await dbContext.SavedReportFilters
            .FirstOrDefaultAsync(f => f.UserId == userId && f.ReportKey == request.ReportKey && f.Name == name, cancellationToken);

        SavedReportFilter filter;
        if (existing is null)
        {
            filter = SavedReportFilter.Create(userId, request.ReportKey, name, request.QueryString);
            await unitOfWork.Repository<SavedReportFilter>().AddAsync(filter, cancellationToken);
        }
        else
        {
            existing.Replace(request.QueryString);
            filter = existing;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(new SavedReportFilterDto(filter.Id, filter.ReportKey, filter.Name, filter.QueryString, filter.CreatedAt));
    }
}

public sealed record DeleteReportFilterCommand(Guid Id) : ICommand<Result>, ISelfScopedRequest;

public sealed class DeleteReportFilterCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<DeleteReportFilterCommand, Result>
{
    public async Task<Result> Handle(DeleteReportFilterCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        // Someone else's filter is not found, not forbidden.
        var filter = await dbContext.SavedReportFilters.FirstOrDefaultAsync(f => f.Id == request.Id && f.UserId == userId, cancellationToken);
        if (filter is null)
            return Result.Failure(Error.NotFound("SavedReportFilter.NotFound", "The saved filter does not exist."));

        dbContext.SavedReportFilters.Remove(filter);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
