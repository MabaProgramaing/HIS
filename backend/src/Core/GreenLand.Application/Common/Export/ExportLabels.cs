using System.Text;

namespace GreenLand.Application.Common.Export;

/// <summary>
/// The words a CSV header and an enum cell are written in (HIS-051). One catalogue keyed by the DTO
/// property name, because the same column means the same thing on every list -- "Number" is the
/// document number wherever it appears -- and one per enum type for the values. A property with no
/// entry fails the export guard test by name, so a new column cannot ship with a humanised English
/// header in an Arabic file.
/// </summary>
public static class ExportLabels
{
    private static readonly Dictionary<string, (string En, string Ar)> Headers = new(StringComparer.Ordinal)
    {
        ["Id"] = ("Id", "المعرّف"),
        ["Number"] = ("Number", "الرقم"),
        ["Code"] = ("Code", "الرمز"),
        ["Name"] = ("Name", "الاسم"),
        ["ArabicName"] = ("Arabic name", "الاسم بالعربية"),
        ["Description"] = ("Description", "الوصف"),
        ["Status"] = ("Status", "الحالة"),
        ["Type"] = ("Type", "النوع"),
        ["Priority"] = ("Priority", "الأولوية"),
        ["Reason"] = ("Reason", "السبب"),
        ["ReasonCode"] = ("Reason code", "رمز السبب"),
        ["Notes"] = ("Notes", "ملاحظات"),
        ["Quantity"] = ("Quantity", "الكمية"),

        // Pharmacy analytics (HIS-122): the turnaround steps, the workload counts and the
        // consumption groupings, so a pharmacy CSV has real Arabic headers rather than English ones.
        ["Step"] = ("Step", "المرحلة"),
        ["Count"] = ("Count", "العدد"),
        ["MeanMinutes"] = ("Mean (minutes)", "المتوسط (دقائق)"),
        ["P50Minutes"] = ("p50 (minutes)", "المئين 50 (دقائق)"),
        ["P90Minutes"] = ("p90 (minutes)", "المئين 90 (دقائق)"),
        ["P99Minutes"] = ("p99 (minutes)", "المئين 99 (دقائق)"),
        ["WithinTargetCount"] = ("Within target", "ضمن الهدف"),
        ["TargetMinutes"] = ("Target (minutes)", "الهدف (دقائق)"),
        ["PharmacyLocationName"] = ("Pharmacy", "الصيدلية"),
        ["UserName"] = ("Staff member", "الموظف"),
        ["VerificationCount"] = ("Verifications", "عمليات التدقيق"),
        ["DispenseCount"] = ("Dispenses", "عمليات الصرف"),
        ["InterventionCount"] = ("Interventions", "التدخلات"),
        ["PreparationCount"] = ("Preparations", "التحضيرات"),
        ["GroupName"] = ("Group", "المجموعة"),
        ["GroupCode"] = ("Group code", "رمز المجموعة"),
        ["QuantityDispensed"] = ("Dispensed", "المصروف"),
        ["QuantityReturned"] = ("Returned", "المرتجع"),
        ["QuantityWasted"] = ("Wasted", "التالف"),
        ["NetQuantity"] = ("Net", "الصافي"),
        ["PatientCount"] = ("Patients", "المرضى"),
        ["CreatedAt"] = ("Created at", "تاريخ الإنشاء"),
        ["CreatedBy"] = ("Created by", "أنشأه"),
        ["IsActive"] = ("Active", "نشط"),
        ["Country"] = ("Country", "الدولة"),
        ["ContactEmail"] = ("Contact e-mail", "البريد الإلكتروني"),
        ["ContactPhone"] = ("Contact phone", "الهاتف"),
        ["Barcode"] = ("Barcode", "الباركود"),
        ["Gtin"] = ("GTIN", "GTIN"),
        ["UdiDeviceIdentifier"] = ("UDI device identifier", "معرّف الجهاز UDI"),
        ["UdiIssuingAgency"] = ("UDI issuing agency", "جهة إصدار UDI"),
        ["CategoryId"] = ("Category id", "معرّف الفئة"),
        ["CategoryName"] = ("Category", "الفئة"),
        ["CategoryArabicName"] = ("Category (Arabic)", "الفئة بالعربية"),
        ["BaseUomId"] = ("Base unit id", "معرّف الوحدة الأساسية"),
        ["BaseUomCode"] = ("Base unit", "الوحدة الأساسية"),
        ["LotTrackingRequired"] = ("Lot tracked", "يتتبّع الدفعات"),
        ["ExpiryTrackingRequired"] = ("Expiry tracked", "يتتبّع الانتهاء"),
        ["SerialTrackingRequired"] = ("Serial tracked", "يتتبّع الأرقام التسلسلية"),
        ["ManufacturerId"] = ("Manufacturer id", "معرّف الشركة المصنّعة"),
        ["MinQuantity"] = ("Minimum quantity", "الحد الأدنى للكمية"),
        ["UnitsPerCarton"] = ("Units per carton", "وحدات لكل كرتون"),
        ["ItemId"] = ("Item id", "معرّف الصنف"),
        ["ItemCode"] = ("Item code", "رمز الصنف"),
        ["ItemName"] = ("Item", "الصنف"),
        ["ItemArabicName"] = ("Item (Arabic)", "الصنف بالعربية"),
        ["WarehouseId"] = ("Warehouse id", "معرّف المستودع"),
        ["WarehouseCode"] = ("Warehouse code", "رمز المستودع"),
        ["WarehouseName"] = ("Warehouse", "المستودع"),
        ["WarehouseArabicName"] = ("Warehouse (Arabic)", "المستودع بالعربية"),
        ["LocationId"] = ("Location id", "معرّف الموقع"),
        ["DestinationWarehouseId"] = ("Destination warehouse id", "معرّف مستودع الوجهة"),
        ["DestinationWarehouseCode"] = ("Destination warehouse code", "رمز مستودع الوجهة"),
        ["DestinationWarehouseName"] = ("Destination warehouse", "مستودع الوجهة"),
        ["DestinationWarehouseArabicName"] = ("Destination warehouse (Arabic)", "مستودع الوجهة بالعربية"),
        ["SourceWarehouseName"] = ("Source warehouse", "مستودع المصدر"),
        ["SourceWarehouseArabicName"] = ("Source warehouse (Arabic)", "مستودع المصدر بالعربية"),
        ["RequestingWarehouseName"] = ("Requesting warehouse", "المستودع الطالب"),
        ["RequestingWarehouseArabicName"] = ("Requesting warehouse (Arabic)", "المستودع الطالب بالعربية"),
        ["SupplyingWarehouseName"] = ("Supplying warehouse", "المستودع المورّد"),
        ["SupplyingWarehouseArabicName"] = ("Supplying warehouse (Arabic)", "المستودع المورّد بالعربية"),
        ["DepartmentWarehouseId"] = ("Department warehouse id", "معرّف مستودع القسم"),
        ["SupplierId"] = ("Supplier id", "معرّف المورد"),
        ["SupplierName"] = ("Supplier", "المورد"),
        ["SupplierArabicName"] = ("Supplier (Arabic)", "المورد بالعربية"),
        ["PurchaseOrderId"] = ("Purchase order id", "معرّف أمر الشراء"),
        ["PurchaseOrderNumber"] = ("Purchase order", "أمر الشراء"),
        ["GoodsReceiptId"] = ("Goods receipt id", "معرّف استلام البضائع"),
        ["ReferenceNumber"] = ("Reference", "المرجع"),
        ["ExternalReference"] = ("External reference", "المرجع الخارجي"),
        ["SourceDocumentReference"] = ("Source document", "المستند المصدر"),
        ["DeliveryNoteNumber"] = ("Delivery note", "إشعار التسليم"),
        ["CarrierReference"] = ("Carrier reference", "مرجع الناقل"),
        ["PackageCondition"] = ("Package condition", "حالة الطرد"),
        ["ReceivedAt"] = ("Received at", "تاريخ الاستلام"),
        ["ReturnedAt"] = ("Returned at", "تاريخ الإرجاع"),
        ["PostedAt"] = ("Posted at", "تاريخ الترحيل"),
        ["RequestedAt"] = ("Requested at", "تاريخ الطلب"),
        ["ApprovedAt"] = ("Approved at", "تاريخ الاعتماد"),
        ["SubmittedAt"] = ("Submitted at", "تاريخ التقديم"),
        ["CompletedAt"] = ("Completed at", "تاريخ الإكمال"),
        ["DisposedAt"] = ("Disposed at", "تاريخ التخلص"),
        ["AnnouncedAt"] = ("Announced at", "تاريخ الإعلان"),
        ["ActivatedAt"] = ("Activated at", "تاريخ التفعيل"),
        ["ClosedAt"] = ("Closed at", "تاريخ الإغلاق"),
        ["ExpectedArrivalDate"] = ("Expected arrival", "الوصول المتوقع"),
        ["ScheduledDate"] = ("Scheduled date", "التاريخ المجدول"),
        ["NeededByDate"] = ("Needed by", "مطلوب بحلول"),
        ["ResponseDueDate"] = ("Response due", "موعد الردود"),
        ["ExpiryDate"] = ("Expiry", "تاريخ الانتهاء"),
        ["LineCount"] = ("Lines", "عدد البنود"),
        ["OpenDiscrepancyCount"] = ("Open discrepancies", "الفروقات المفتوحة"),
        ["AffectedLotCount"] = ("Affected lots", "الدفعات المتأثرة"),
        ["InvitedCount"] = ("Invited", "المدعوّون"),
        ["RespondedCount"] = ("Responded", "الردود"),
        ["Version"] = ("Version", "الإصدار"),
        ["TotalAnnouncedQuantity"] = ("Announced quantity", "الكمية المعلنة"),
        ["TotalRequestedQuantity"] = ("Requested quantity", "الكمية المطلوبة"),
        ["TotalOutstandingQuantity"] = ("Outstanding quantity", "الكمية المتبقية"),
        ["TotalDispatchedQuantity"] = ("Dispatched quantity", "الكمية المرسلة"),
        ["TotalVarianceQuantity"] = ("Variance quantity", "كمية الفرق"),
        ["TotalQuantity"] = ("Total quantity", "الكمية الإجمالية"),
        ["TotalQuantityBlocked"] = ("Quantity blocked", "الكمية المحظورة"),
        ["TotalAbsoluteDifference"] = ("Total difference", "إجمالي الفرق"),
        ["TotalValueImpact"] = ("Value impact", "الأثر على القيمة"),
        ["EstimatedTotal"] = ("Estimated total", "الإجمالي التقديري"),
        ["EstimatedValue"] = ("Estimated value", "القيمة التقديرية"),
        ["HasBackorder"] = ("Backorder", "طلب متأخر"),
        ["HasDiscrepancy"] = ("Discrepancy", "فرق"),
        ["HasControlledItem"] = ("Controlled item", "يتضمن صنفاً مراقباً"),
        ["RequestorId"] = ("Requestor id", "معرّف الطالب"),
        ["LotNumber"] = ("Lot", "الدفعة"),
        ["StockLotId"] = ("Lot id", "معرّف الدفعة"),
        ["StockSerialId"] = ("Serial id", "معرّف الرقم التسلسلي"),
        ["SourceStockStatus"] = ("Source stock status", "حالة المخزون المصدر"),
        ["Method"] = ("Method", "الطريقة"),
        ["Justification"] = ("Justification", "المبرر"),
        ["RequestedByUserId"] = ("Requested by (user id)", "طلبه (معرّف المستخدم)"),
        ["ApprovedByUserId"] = ("Approved by (user id)", "اعتمده (معرّف المستخدم)"),
        ["DisposedByUserId"] = ("Disposed by (user id)", "تخلّص منه (معرّف المستخدم)"),
        ["WitnessedByUserId"] = ("Witnessed by (user id)", "شهد عليه (معرّف المستخدم)"),
        ["RejectionReason"] = ("Rejection reason", "سبب الرفض"),
        ["DestructionCertificateReference"] = ("Destruction certificate", "شهادة الإتلاف"),
        ["PostedTransactionId"] = ("Posted transaction id", "معرّف الحركة المرحّلة"),
        ["SourceTransactionId"] = ("Source transaction id", "معرّف الحركة المصدر"),
        ["ReversalOfTransactionId"] = ("Reverses transaction id", "يعكس الحركة"),
        ["ReturnType"] = ("Return type", "نوع الإرجاع"),
        ["Condition"] = ("Condition", "الحالة المادية"),
        ["Disposition"] = ("Disposition", "التصرّف"),
        ["EvidenceNote"] = ("Evidence note", "ملاحظة الإثبات"),
        ["Source"] = ("Source", "المصدر"),
        ["Classification"] = ("Classification", "التصنيف"),
        ["NoticeText"] = ("Notice", "نص الإشعار"),
        ["ClosureNote"] = ("Closure note", "ملاحظة الإغلاق"),
    };

    /// <summary>Enum values by type and member; a value with no entry is written as its humanised name in both languages.</summary>
    private static readonly Dictionary<string, (string En, string Ar)> Enums = new(StringComparer.Ordinal)
    {
        // Shared statuses
        ["Draft"] = ("Draft", "مسودة"),
        ["Submitted"] = ("Submitted", "مقدَّم"),
        ["Approved"] = ("Approved", "معتمد"),
        ["Rejected"] = ("Rejected", "مرفوض"),
        ["Cancelled"] = ("Cancelled", "ملغى"),
        ["Closed"] = ("Closed", "مغلق"),
        ["Completed"] = ("Completed", "مكتمل"),
        ["Posted"] = ("Posted", "مرحَّل"),
        ["Voided"] = ("Voided", "ملغى الترحيل"),
        ["Pending"] = ("Pending", "معلّق"),
        ["Active"] = ("Active", "نشط"),
        ["Planned"] = ("Planned", "مخطط"),
        ["InProgress"] = ("In progress", "قيد التنفيذ"),
        ["Received"] = ("Received", "مستلَم"),
        ["PartiallyReceived"] = ("Partially received", "مستلَم جزئياً"),
        ["PendingExternalApproval"] = ("Pending external approval", "بانتظار اعتماد خارجي"),
        ["PendingInspection"] = ("Pending inspection", "بانتظار الفحص"),
        ["PartiallyInspected"] = ("Partially inspected", "مفحوص جزئياً"),
        ["Inspected"] = ("Inspected", "مفحوص"),
        ["Announced"] = ("Announced", "معلَن"),
        ["Picked"] = ("Picked", "مجهَّز"),
        ["Dispatched"] = ("Dispatched", "مرسَل"),
        ["InTransit"] = ("In transit", "قيد النقل"),
        ["Delivered"] = ("Delivered", "مسلَّم"),
        ["Disposed"] = ("Disposed", "تم التخلص"),
        ["Open"] = ("Open", "مفتوح"),
        ["Resolved"] = ("Resolved", "محلول"),
        // Priorities
        ["Routine"] = ("Routine", "عادي"),
        ["Normal"] = ("Normal", "عادي"),
        ["Urgent"] = ("Urgent", "عاجل"),
        ["Stat"] = ("STAT", "فوري"),
        ["High"] = ("High", "مرتفع"),
        ["Low"] = ("Low", "منخفض"),
        ["Medium"] = ("Medium", "متوسط"),
        ["Critical"] = ("Critical", "حرج"),
        // Stock status
        ["Available"] = ("Available", "متاح"),
        ["Reserved"] = ("Reserved", "محجوز"),
        ["Quarantine"] = ("Quarantine", "حجر"),
        ["Damaged"] = ("Damaged", "تالف"),
        ["Expired"] = ("Expired", "منتهي الصلاحية"),
        ["RecallHold"] = ("Recall hold", "محجوز للاستدعاء"),
        // Transaction types
        ["OpeningBalance"] = ("Opening balance", "رصيد افتتاحي"),
        ["Receipt"] = ("Receipt", "استلام"),
        ["Issue"] = ("Issue", "صرف"),
        ["PositiveAdjustment"] = ("Positive adjustment", "تسوية بالزيادة"),
        ["NegativeAdjustment"] = ("Negative adjustment", "تسوية بالنقص"),
        ["TransferIn"] = ("Transfer in", "تحويل وارد"),
        ["TransferOut"] = ("Transfer out", "تحويل صادر"),
        ["Return"] = ("Return", "إرجاع"),
        ["Disposal"] = ("Disposal", "تخلص"),
        ["Consumption"] = ("Consumption", "استهلاك"),
        // Package condition, recall, returns, disposal
        ["Intact"] = ("Intact", "سليم"),
        ["Supplier"] = ("Supplier", "المورد"),
        ["Manufacturer"] = ("Manufacturer", "الشركة المصنّعة"),
        ["Regulator"] = ("Regulator", "الجهة الرقابية"),
        ["Internal"] = ("Internal", "داخلي"),
        ["ClassI"] = ("Class I", "الفئة الأولى"),
        ["ClassII"] = ("Class II", "الفئة الثانية"),
        ["ClassIII"] = ("Class III", "الفئة الثالثة"),
        ["Restock"] = ("Restock", "إعادة للمخزون"),
        ["Destroy"] = ("Destroy", "إتلاف"),
        ["ReturnToSupplier"] = ("Return to supplier", "إرجاع للمورد"),
        ["Unopened"] = ("Unopened", "غير مفتوح"),
        ["Opened"] = ("Opened", "مفتوح"),
        ["Incineration"] = ("Incineration", "حرق"),
        ["Landfill"] = ("Landfill", "دفن"),
        ["Recycling"] = ("Recycling", "إعادة تدوير"),
    };

    public static (string En, string Ar) Header(string propertyName)
    {
        if (Headers.TryGetValue(propertyName, out var label))
            return label;

        throw new InvalidOperationException(
            $"No export label for column '{propertyName}'. Add it to ExportLabels.Headers so the CSV header is right in both languages.");
    }

    public static bool HasHeader(string propertyName) => Headers.ContainsKey(propertyName);

    public static string Enum(Enum value, string language)
    {
        var name = value.ToString();
        if (Enums.TryGetValue(name, out var label))
            return language == ExportLanguage.Arabic ? label.Ar : label.En;

        return Humanise(name);
    }

    /// <summary>"ExpectedArrivalDate" reads as "Expected Arrival Date"; the enum name is the value's only documentation.</summary>
    public static string Humanise(string name)
    {
        var builder = new StringBuilder(name.Length + 4);

        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]) && (char.IsLower(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]))))
                builder.Append(' ');

            builder.Append(name[i]);
        }

        return builder.ToString();
    }
}
