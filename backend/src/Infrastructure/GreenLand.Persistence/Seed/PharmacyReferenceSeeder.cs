using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// Seeds the controlled vocabularies the pharmacy domain selects from (spec §7). These live in the
/// shared clinical catalog rather than in pharmacy-private master tables so that a route or dose
/// unit means the same thing to the prescriber and to the pharmacist -- the spec's structured-data
/// rule is about one governed vocabulary, not about one per module.
///
/// Idempotent per row, like <see cref="ClinicalReferenceSeeder"/>: existing codes are never
/// overwritten, so a hospital's localizations survive every deploy.
/// </summary>
public static class PharmacyReferenceSeeder
{
    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var catalogs = new (string Code, string NameEn, string NameAr, (string Code, string En, string? Ar)[] Items)[]
        {
            ("dose-form", "Dose Forms", "الأشكال الصيدلانية", new (string, string, string?)[]
            {
                ("TABLET", "Tablet", "قرص"),
                ("CAPSULE", "Capsule", "كبسولة"),
                ("ORAL-SOLUTION", "Oral solution", "محلول فموي"),
                ("ORAL-SUSPENSION", "Oral suspension", "معلق فموي"),
                ("SYRUP", "Syrup", "شراب"),
                ("INJECTION", "Injection", "حقنة"),
                ("POWDER-INJECTION", "Powder for injection", "مسحوق للحقن"),
                ("INFUSION", "Infusion", "محلول وريدي"),
                ("CREAM", "Cream", "كريم"),
                ("OINTMENT", "Ointment", "مرهم"),
                ("GEL", "Gel", "جل"),
                ("EYE-DROPS", "Eye drops", "قطرة عين"),
                ("EAR-DROPS", "Ear drops", "قطرة أذن"),
                ("NASAL-SPRAY", "Nasal spray", "بخاخ أنف"),
                ("INHALER", "Inhaler", "بخاخ استنشاق"),
                ("NEBULIZER", "Nebulizer solution", "محلول استنشاق"),
                ("SUPPOSITORY", "Suppository", "تحميلة"),
                ("PATCH", "Transdermal patch", "لصقة جلدية"),
                ("SACHET", "Sachet", "كيس"),
            }),
            ("storage-condition", "Storage Conditions", "شروط التخزين", new (string, string, string?)[]
            {
                ("ROOM-TEMP", "Room temperature (15-25 C)", "حرارة الغرفة (15-25 م)"),
                ("REFRIGERATED", "Refrigerated (2-8 C)", "مبرد (2-8 م)"),
                ("FROZEN", "Frozen (-20 C)", "مجمد (-20 م)"),
                ("PROTECT-LIGHT", "Protect from light", "يحفظ بعيدا عن الضوء"),
                ("PROTECT-MOISTURE", "Protect from moisture", "يحفظ بعيدا عن الرطوبة"),
                ("CONTROLLED-AMBIENT", "Controlled ambient", "بيئة محكومة"),
            }),
            ("controlled-category", "Controlled Drug Categories", "فئات الأدوية الخاضعة للرقابة", new (string, string, string?)[]
            {
                ("NARCOTIC", "Narcotic", "مخدر"),
                ("PSYCHOTROPIC", "Psychotropic", "مؤثر عقلي"),
                ("PRECURSOR", "Controlled precursor", "سليفة خاضعة للرقابة"),
                ("SCHEDULE-1", "Schedule I", "الجدول الأول"),
                ("SCHEDULE-2", "Schedule II", "الجدول الثاني"),
                ("SCHEDULE-3", "Schedule III", "الجدول الثالث"),
                ("SCHEDULE-4", "Schedule IV", "الجدول الرابع"),
                ("SCHEDULE-5", "Schedule V", "الجدول الخامس"),
            }),
            ("lasa-group", "Look-Alike / Sound-Alike Groups", "مجموعات الأدوية المتشابهة", new (string, string, string?)[]
            {
                ("INSULIN", "Insulin products", "منتجات الأنسولين"),
                ("HEPARIN", "Heparin products", "منتجات الهيبارين"),
                ("CEPHALOSPORIN-CEF", "Cef- cephalosporins", "سيفالوسبورينات"),
                ("VINCA-ALKALOID", "Vinca alkaloids", "قلويدات الفينكا"),
            }),
            ("pregnancy-category", "Pregnancy Categories", "فئات الحمل", new (string, string, string?)[]
            {
                ("A", "Category A", "الفئة أ"),
                ("B", "Category B", "الفئة ب"),
                ("C", "Category C", "الفئة ج"),
                ("D", "Category D", "الفئة د"),
                ("X", "Category X (contraindicated)", "الفئة س (ممنوع)"),
                ("NOT-ASSIGNED", "Not assigned", "غير محدد"),
            }),
            ("patient-type", "Patient Types", "أنواع المرضى", new (string, string, string?)[]
            {
                ("INPATIENT", "Inpatient", "مريض مقيم"),
                ("OUTPATIENT", "Outpatient", "مريض عيادة"),
                ("EMERGENCY", "Emergency", "طوارئ"),
                ("DAY-CASE", "Day case", "حالة يومية"),
                ("NEONATE", "Neonate", "حديث الولادة"),
                ("PEDIATRIC", "Pediatric", "طفل"),
            }),
            ("reason-pharmacy-return", "Medication Return Reasons", "أسباب إرجاع الأدوية", new (string, string, string?)[]
            {
                ("DISCONTINUED", "Order discontinued", "أُوقف الأمر الدوائي"),
                ("DOSE-CHANGED", "Dose changed", "تغيّرت الجرعة"),
                ("PATIENT-DISCHARGED", "Patient discharged", "خروج المريض"),
                ("PATIENT-REFUSED", "Patient refused", "رفض المريض"),
                ("DOSE-HELD", "Dose held", "تعليق الجرعة"),
                ("TRANSFERRED", "Patient transferred", "نقل المريض"),
                ("SURPLUS", "Surplus ward stock", "فائض مخزون القسم"),
            }),
            ("reason-pharmacy-waste", "Medication Waste Reasons", "أسباب إتلاف الأدوية", new (string, string, string?)[]
            {
                ("EXPIRED", "Expired", "منتهي الصلاحية"),
                ("DAMAGED", "Damaged packaging", "تلف العبوة"),
                ("CONTAMINATED", "Contaminated", "ملوّث"),
                ("TEMPERATURE-EXCURSION", "Temperature excursion", "خروج عن نطاق الحرارة"),
                ("PARTIAL-DOSE", "Partial dose remainder", "متبقي جرعة جزئية"),
                ("PREPARED-NOT-USED", "Prepared but not administered", "حُضّر ولم يُعطَ"),
                ("RECALLED", "Recalled lot", "تشغيلة مسحوبة"),
                ("SPILLED", "Spilled or broken", "مسكوب أو مكسور"),
            }),
            ("reason-controlled-discrepancy", "Controlled Discrepancy Resolutions", "أسباب حسم فروقات الأدوية الخاضعة للرقابة", new (string, string, string?)[]
            {
                ("RECORDING-ERROR", "Recording error corrected", "خطأ تسجيل تم تصحيحه"),
                ("COUNT-ERROR", "Miscount corrected", "خطأ عدّ تم تصحيحه"),
                ("UNRECORDED-WASTE", "Waste not recorded at the time", "إتلاف لم يُسجّل في حينه"),
                ("UNRECORDED-RETURN", "Return not recorded at the time", "إرجاع لم يُسجّل في حينه"),
                ("BREAKAGE", "Breakage or spillage", "كسر أو انسكاب"),
                ("PENDING-INVESTIGATION", "Referred to compliance", "أُحيل إلى الالتزام"),
                ("THEFT-SUSPECTED", "Suspected diversion or theft", "اشتباه تحويل أو سرقة"),
            }),
            ("reason-preparation-rejection", "Preparation Rejection Reasons", "أسباب رفض التحضير", new (string, string, string?)[]
            {
                ("YIELD-OUT-OF-TOLERANCE", "Yield outside tolerance", "الناتج خارج نطاق التفاوت"),
                ("VISUAL-DEFECT", "Visual defect or particulate", "عيب ظاهري أو جسيمات"),
                ("WRONG-INGREDIENT", "Wrong ingredient or strength", "مكوّن أو تركيز خاطئ"),
                ("STERILITY-BREACH", "Sterility breach", "إخلال بالتعقيم"),
                ("PROCEDURE-DEVIATION", "Procedure deviation", "انحراف عن الإجراء"),
                ("LABEL-ERROR", "Labelling error", "خطأ في الملصق"),
                ("EXPIRED-INGREDIENT", "Expired ingredient used", "استخدام مكوّن منتهي"),
                ("ENVIRONMENTAL-EXCURSION", "Environmental excursion", "خروج عن الظروف البيئية"),
            }),
            // Why a chemotherapy dose differs from the approved regimen (HIS-113, spec §35). Coded
            // because "dose reduced" and "reduced for neutropenia" are different facts, and only the
            // second one answers a question a year later.
            ("oncology-dose-deviation", "Oncology Dose Deviation Reasons", "أسباب انحراف جرعة العلاج الكيماوي", new (string, string, string?)[]
            {
                ("HAEMATOLOGIC-TOXICITY", "Reduced for haematologic toxicity", "خُفّضت لسمية دموية"),
                ("ORGAN-DYSFUNCTION", "Reduced for renal or hepatic dysfunction", "خُفّضت لقصور كلوي أو كبدي"),
                ("PERFORMANCE-STATUS", "Reduced for performance status or age", "خُفّضت للحالة العامة أو العمر"),
                ("PRIOR-REACTION", "Reduced after a previous reaction", "خُفّضت بعد تفاعل سابق"),
                ("TUMOUR-BOARD", "Tumour board decision", "قرار مجلس الأورام"),
                ("CLINICAL-TRIAL", "Trial protocol requires it", "يقتضيه بروتوكول دراسة"),
                ("ROUNDING-TO-VIAL", "Rounded to a whole vial", "تقريب إلى فيال كامل"),
                ("PRESCRIBER-DIRECTION", "Prescriber directed, documented", "توجيه الواصف موثَّق"),
            }),
            ("reason-medication-shortage", "Shortage Reasons", "أسباب النقص", new (string, string, string?)[]
            {
                ("MANUFACTURING", "Manufacturing problem", "مشكلة في التصنيع"),
                ("SUPPLY-INTERRUPTION", "Supply interruption", "انقطاع التوريد"),
                ("DISCONTINUED", "Product discontinued", "إيقاف المنتج"),
                ("DEMAND-SURGE", "Surge in demand", "ارتفاع مفاجئ في الطلب"),
                ("RAW-MATERIAL", "Raw material unavailable", "عدم توفر المادة الخام"),
                ("REGULATORY-HOLD", "Regulatory hold", "إيقاف تنظيمي"),
                ("RECALL", "Withdrawn by a recall", "سُحب بموجب استدعاء"),
                ("IMPORT-DELAY", "Import or customs delay", "تأخير الاستيراد أو الجمارك"),
            }),
            ("reason-lot-override", "Lot Override Reasons", "أسباب تجاوز الدفعة المقترحة", new (string, string, string?)[]
            {
                ("PATIENT-CONTINUITY", "Same lot as the patient's previous supply", "نفس دفعة الإمداد السابق للمريض"),
                ("SHORT-COURSE", "Short course; shelf life is sufficient", "علاج قصير؛ الصلاحية كافية"),
                ("SUGGESTED-LOT-DAMAGED", "Suggested lot's pack is damaged", "عبوة الدفعة المقترحة تالفة"),
                ("SUGGESTED-LOT-RESERVED", "Suggested lot is held for another patient", "الدفعة المقترحة محجوزة لمريض آخر"),
                ("MANUFACTURER-REQUESTED", "Specific manufacturer requested", "طُلبت شركة مصنّعة محددة"),
                ("CLINICAL-TRIAL", "Trial or study batch required", "مطلوب دفعة تجربة أو دراسة"),
                ("OTHER", "Other (see comment)", "أخرى (انظر التعليق)"),
            }),
            ("reason-label-reprint", "Label Reprint Reasons", "أسباب إعادة طباعة الملصق", new (string, string, string?)[]
            {
                ("PRINTER-JAM", "Printer jammed or misprinted", "انحشار الطابعة أو طباعة تالفة"),
                ("LABEL-DAMAGED", "Label damaged or illegible", "الملصق تالف أو غير مقروء"),
                ("LABEL-LOST", "Label lost before application", "فُقد الملصق قبل لصقه"),
                ("WRONG-TEMPLATE", "Printed with the wrong template", "طُبع بقالب خاطئ"),
                ("EXTRA-COPY", "Additional copy required for the record", "نسخة إضافية مطلوبة للسجل"),
                ("OTHER", "Other (see comment)", "أخرى (انظر التعليق)"),
            }),
            ("reason-high-alert-override", "High-Alert Control Override Reasons", "أسباب تجاوز ضوابط الأدوية عالية الخطورة", new (string, string, string?)[]
            {
                ("NO-SECOND-PHARMACIST", "No second pharmacist on duty", "لا يوجد صيدلي ثانٍ في الوردية"),
                ("EMERGENCY", "Emergency: the patient could not wait", "حالة طارئة: لم يكن بالإمكان انتظار المريض"),
                ("SCANNER-UNAVAILABLE", "Scanner or barcode unreadable", "الماسح غير متاح أو الباركود غير مقروء"),
                ("SYSTEM-DOWNTIME", "Recorded after a downtime period", "سُجّل بعد فترة توقف النظام"),
                ("CHECK-DONE-ON-PAPER", "Check performed and recorded on paper", "أُجري التحقق وسُجّل ورقيًا"),
                ("OTHER", "Other (see comment)", "أخرى (انظر التعليق)"),
            }),
            ("reason-non-formulary-request", "Non-Formulary Request Reasons", "أسباب طلب دواء خارج القائمة", new (string, string, string?)[]
            {
                ("FIRST-LINE-FAILED", "First-line formulary option failed", "أخفق الخيار الأول من القائمة"),
                ("CONTRAINDICATED", "Formulary option is contraindicated for this patient", "خيار القائمة مضاد استطباب لهذا المريض"),
                ("ALLERGY", "Patient is allergic to the formulary option", "المريض لديه حساسية تجاه خيار القائمة"),
                ("FORMULARY-SHORTAGE", "Formulary option is short or unavailable", "خيار القائمة غير متوفر أو ناقص"),
                ("CONTINUITY-OF-CARE", "Continuing therapy started elsewhere", "استكمال علاج بدأ في مكان آخر"),
                ("SPECIALIST-REQUEST", "Requested by the treating specialist", "بطلب من الطبيب الأخصائي المعالج"),
                ("CLINICAL-TRIAL", "Required by a trial or study protocol", "مطلوب حسب بروتوكول دراسة أو تجربة"),
                ("OTHER", "Other (see note)", "أخرى (انظر الملاحظة)"),
            }),
            ("reason-counseling-not-given", "Counseling Not Given Reasons", "أسباب عدم تقديم الإرشاد", new (string, string, string?)[]
            {
                ("PATIENT-DECLINED", "Patient declined counselling", "رفض المريض الإرشاد"),
                ("PATIENT-IN-A-HURRY", "Patient could not wait", "لم يستطع المريض الانتظار"),
                ("COLLECTED-BY-REPRESENTATIVE", "Collected by someone other than the patient", "استلمها شخص غير المريض"),
                ("LANGUAGE-BARRIER", "No interpreter available", "لا يتوفر مترجم"),
                ("PATIENT-UNABLE", "Patient not able to take part", "المريض غير قادر على المشاركة"),
                ("ALREADY-COUNSELED", "Counselled on an earlier fill of the same medicine", "قُدِّم الإرشاد عند صرف سابق للدواء نفسه"),
                ("OTHER", "Other (see comment)", "أخرى (انظر التعليق)"),
            }),
            ("counseling-topic", "Counseling Topics", "مواضيع الإرشاد الدوائي", new (string, string, string?)[]
            {
                ("INDICATION", "What the medicine is for", "دواعي استعمال الدواء"),
                ("DOSE-AND-SCHEDULE", "Dose and when to take it", "الجرعة ومواعيد تناولها"),
                ("ADMINISTRATION-TECHNIQUE", "How to use it (technique demonstrated)", "طريقة الاستعمال (مع العرض العملي)"),
                ("MISSED-DOSE", "What to do about a missed dose", "ماذا يفعل عند نسيان جرعة"),
                ("SIDE-EFFECTS", "Common and serious side effects", "الأعراض الجانبية الشائعة والخطيرة"),
                ("INTERACTIONS", "Interactions with food, drink or other medicines", "التداخلات مع الطعام أو الشراب أو الأدوية"),
                ("STORAGE", "How to store it", "طريقة التخزين"),
                ("DURATION-AND-ADHERENCE", "Finishing the course", "إكمال مدة العلاج"),
                ("MONITORING", "Tests or monitoring needed", "الفحوصات أو المتابعة اللازمة"),
                ("DISPOSAL", "Disposing of what is left over", "التخلص من المتبقي"),
                ("WHEN-TO-SEEK-HELP", "When to come back or seek help", "متى يعود أو يطلب المساعدة"),
            }),
            // §14 asks for the reason a person was working out of hours, and a reason nobody can
            // count is a reason nobody reviews.
            ("reason-after-hours-access", "After-Hours Access Reasons", "أسباب العمل خارج الدوام", new (string, string, string?)[]
            {
                ("STAT-ORDER", "A STAT order could not wait", "أمر عاجل لا يحتمل الانتظار"),
                ("EMERGENCY-CASE", "Emergency case in theatre or resuscitation", "حالة طارئة في العمليات أو الإنعاش"),
                ("WARD-URGENT-SUPPLY", "Urgent ward supply", "تزويد عاجل لجناح"),
                ("CONTROLLED-COUNT", "Controlled-drug count at shift handover", "جرد المواد الخاضعة للرقابة عند تسليم الوردية"),
                ("ON-CALL-COVER", "On-call cover for a closed satellite", "تغطية مناوبة لصيدلية فرعية مغلقة"),
                ("OTHER", "Other (see note)", "أخرى (انظر الملاحظة)"),
            }),
            // A regulator counts destruction methods, so the method is a coded item (spec §22).
            ("controlled-destruction-method", "Controlled Destruction Methods", "طرق إتلاف المواد الخاضعة للرقابة", new (string, string, string?)[]
            {
                ("DENATURING-KIT", "Denaturing kit", "عدة تعطيل الفعالية"),
                ("INCINERATION", "Incineration by a licensed contractor", "الترميد عبر متعهد مرخص"),
                ("CHEMICAL-NEUTRALISATION", "Chemical neutralisation", "التعطيل الكيميائي"),
                ("REGULATOR-COLLECTION", "Collected by the regulator", "تسليم للجهة الرقابية"),
                ("OTHER", "Other (see note)", "أخرى (انظر الملاحظة)"),
            }),
            // §23 counts indications, so the indication is a coded item and never a note. The list
            // is the usual syndromic one a stewardship programme reports by; a hospital adds its own.
            ("antimicrobial-indication", "Antimicrobial Indications", "دواعي استعمال مضادات الميكروبات", new (string, string, string?)[]
            {
                ("CAP", "Community-acquired pneumonia", "الالتهاب الرئوي المكتسب من المجتمع"),
                ("HAP", "Hospital-acquired pneumonia", "الالتهاب الرئوي المكتسب من المستشفى"),
                ("VAP", "Ventilator-associated pneumonia", "الالتهاب الرئوي المرتبط بالتنفس الصناعي"),
                ("UTI", "Urinary tract infection", "التهاب المسالك البولية"),
                ("SSTI", "Skin and soft-tissue infection", "التهاب الجلد والأنسجة الرخوة"),
                ("IAI", "Intra-abdominal infection", "التهاب داخل البطن"),
                ("BSI", "Bloodstream infection", "التهاب مجرى الدم"),
                ("CNS", "Central nervous system infection", "التهاب الجهاز العصبي المركزي"),
                ("BONE-JOINT", "Bone and joint infection", "التهاب العظام والمفاصل"),
                ("NEUTROPENIC-FEVER", "Febrile neutropenia", "الحمى مع قلة العدلات"),
                ("SURGICAL-PROPHYLAXIS", "Surgical prophylaxis", "الوقاية الجراحية"),
                ("MEDICAL-PROPHYLAXIS", "Medical prophylaxis", "الوقاية الطبية"),
                ("EMPIRIC-SEPSIS", "Empirical therapy for suspected sepsis", "علاج تجريبي لاشتباه الإنتان"),
                ("OTHER", "Other (see note)", "أخرى (انظر الملاحظة)"),
            }),
            // Why a course ended, for the same reason: "how many ended because the culture was
            // negative" is a question the programme has to answer.
            ("reason-antimicrobial-stop", "Antimicrobial Stop Reasons", "أسباب إيقاف مضادات الميكروبات", new (string, string, string?)[]
            {
                ("COURSE-COMPLETED", "Planned course finished", "اكتمل الكورس المخطط"),
                ("DE-ESCALATED", "Narrowed after the culture reported", "تم التضييق بعد ظهور الزرعة"),
                ("ESCALATED", "Broadened for resistance or no response", "تم التوسيع لمقاومة أو عدم استجابة"),
                ("SWITCHED-TO-ORAL", "Switched from intravenous to oral", "تحويل من الوريد إلى الفم"),
                ("INFECTION-EXCLUDED", "Infection ruled out", "استُبعدت العدوى"),
                ("ADVERSE-REACTION", "Adverse reaction", "تفاعل ضار"),
                ("NO-LONGER-APPLICABLE", "No longer applicable", "لم يعد منطبقاً"),
            }),
            ("identification-type", "Identification Types", "أنواع إثبات الهوية", new (string, string, string?)[]
            {
                ("NATIONAL-ID", "National identity card", "بطاقة الهوية الوطنية"),
                ("PASSPORT", "Passport", "جواز السفر"),
                ("RESIDENCE-PERMIT", "Residence permit", "إقامة"),
                ("DRIVING-LICENCE", "Driving licence", "رخصة القيادة"),
                ("HOSPITAL-CARD", "Hospital card", "بطاقة المستشفى"),
                ("STAFF-BADGE", "Staff badge", "بطاقة موظف"),
            }),
            ("patient-relationship", "Relationship to Patient", "صلة القرابة بالمريض", new (string, string, string?)[]
            {
                ("SELF", "The patient", "المريض نفسه"),
                ("PARENT", "Parent", "أحد الوالدين"),
                ("CHILD", "Son or daughter", "ابن أو ابنة"),
                ("SPOUSE", "Spouse", "الزوج أو الزوجة"),
                ("SIBLING", "Brother or sister", "أخ أو أخت"),
                ("CARER", "Carer", "مقدّم الرعاية"),
                ("GUARDIAN", "Legal guardian", "الوصي القانوني"),
                ("COURIER", "Courier or ward runner", "مندوب توصيل أو مراسل قسم"),
                ("OTHER", "Other (see comment)", "أخرى (انظر التعليق)"),
            }),
            ("reason-refill-override", "Refill Override Reasons", "أسباب تجاوز قيود إعادة الصرف", new (string, string, string?)[]
            {
                ("PATIENT-TRAVELLING", "Patient is travelling and needs the supply early", "المريض مسافر ويحتاج الكمية مبكرًا"),
                ("SUPPLY-LOST", "Previous supply lost, damaged or stolen", "الكمية السابقة فُقدت أو تلفت أو سُرقت"),
                ("DOSE-INCREASED", "Dose increased, so the previous supply ran out sooner", "زيدت الجرعة فنفدت الكمية السابقة مبكرًا"),
                ("PRESCRIBER-CONFIRMED", "Prescriber confirmed the early supply", "أكّد الطبيب الواصف الصرف المبكر"),
                ("DIFFERENT-INDICATION", "The other dispense was for a different indication", "الصرف الآخر كان لدواعٍ مختلفة"),
                ("OTHER", "Other (see comment)", "أخرى (انظر التعليق)"),
            }),
            ("reason-retrospective-dispense", "Retrospective Dispense Reasons", "أسباب الصرف بأثر رجعي", new (string, string, string?)[]
            {
                ("DOSE-GIVEN-BEFORE-STOP", "Dose left the shelf before the stop reached pharmacy", "غادرت الجرعة الرف قبل وصول الإيقاف إلى الصيدلية"),
                ("LATE-ORDER-ENTRY", "Order was discontinued in the record after the dose was given", "أُوقف الطلب في السجل بعد إعطاء الجرعة"),
                ("SYSTEM-OUTAGE", "Dispensed during a downtime period, recorded afterwards", "صُرف أثناء توقف النظام وسُجّل لاحقًا"),
                ("CORRECTING-A-MISSED-RECORD", "Correcting a dispense that was never recorded", "تصحيح صرف لم يُسجَّل"),
                ("OTHER", "Other (see comment)", "أخرى (انظر التعليق)"),
            }),
            ("reason-acceptance-rejection", "Acceptance Rejection Reasons", "أسباب رفض الاستلام الصيدلاني", new (string, string, string?)[]
            {
                ("COLD-CHAIN-BREACH", "Cold chain broken in transit", "انقطاع سلسلة التبريد أثناء النقل"),
                ("MANUFACTURER-NOT-APPROVED", "Manufacturer is not the approved one", "الشركة المصنّعة ليست المعتمدة"),
                ("SHORT-SHELF-LIFE", "Remaining shelf life too short on arrival", "الصلاحية المتبقية قصيرة عند الوصول"),
                ("LOT-ILLEGIBLE", "Lot number or expiry not legible", "رقم الدفعة أو تاريخ الانتهاء غير مقروء"),
                ("PACKAGING-DAMAGED", "Primary packaging damaged", "العبوة الأولية تالفة"),
                ("NO-CERTIFICATE", "Certificate of analysis missing", "شهادة التحليل مفقودة"),
                ("WRONG-PRODUCT", "Delivered product does not match the order", "المنتج المسلّم لا يطابق الطلب"),
                ("OTHER", "Other (see comment)", "أخرى (انظر التعليق)"),
            }),
            ("reason-reconciliation-change", "Reconciliation Decision Reasons", "أسباب قرارات مطابقة الأدوية", new (string, string, string?)[]
            {
                ("DUPLICATE-THERAPY", "Duplicate therapy", "ازدواج علاجي"),
                ("NOT-INDICATED", "No longer indicated", "لم تعد هناك دواعٍ للاستعمال"),
                ("ADVERSE-REACTION", "Adverse reaction", "تفاعل دوائي ضار"),
                ("INTERACTION", "Interaction with a new medicine", "تداخل مع دواء جديد"),
                ("RENAL-HEPATIC", "Renal or hepatic function changed", "تغيّر وظائف الكلى أو الكبد"),
                ("NOT-ON-FORMULARY", "Not on the hospital formulary", "غير مدرج في دليل الأدوية"),
                ("DOSE-ADJUSTED", "Dose adjusted for this admission", "تعديل الجرعة لهذا الدخول"),
                ("PATIENT-NOT-TAKING", "Patient was not actually taking it", "المريض لم يكن يتناوله فعلياً"),
                ("SUPPLY-UNAVAILABLE", "Product not available here", "المنتج غير متوفر هنا"),
                ("PRESCRIBER-DECISION", "Prescriber's decision", "قرار الطبيب"),
            }),
            ("reason-medication-substitution", "Substitution Reasons", "أسباب الاستبدال", new (string, string, string?)[]
            {
                ("SHORTAGE", "Ordered medication is short", "الدواء المطلوب غير متوفر"),
                ("NOT-STOCKED", "Ordered product is not stocked here", "المنتج المطلوب غير مخزّن هنا"),
                ("FORMULARY", "Formulary preference", "تفضيل دليل الأدوية"),
                ("GENERIC-POLICY", "Generic substitution policy", "سياسة الاستبدال بالجنيس"),
                ("PATIENT-INTOLERANCE", "Patient intolerance to the ordered product", "عدم تحمّل المريض للمنتج المطلوب"),
                ("COST", "Cost-effective equivalent", "بديل أوفر بنفس الفاعلية"),
                ("PRESCRIBER-REQUEST", "Prescriber requested the change", "طلب الطبيب التغيير"),
            }),
            ("preparation-safety-check", "Hazardous Preparation Checks", "فحوص التحضير الخطر", new (string, string, string?)[]
            {
                ("PPE-WORN", "Personal protective equipment worn", "ارتداء معدات الوقاية الشخصية"),
                ("BSC-CERTIFIED", "Biological safety cabinet in date", "خزانة السلامة البيولوجية سارية المعايرة"),
                ("CSTD-USED", "Closed-system transfer device used", "استخدام جهاز نقل مغلق"),
                ("SPILL-KIT", "Spill kit available in the area", "توفر عدة معالجة الانسكاب"),
                ("WASTE-CONTAINER", "Hazardous waste container in place", "توفر حاوية النفايات الخطرة"),
                ("AREA-CLEARED", "Work area cleared of other products", "إخلاء منطقة العمل من المنتجات الأخرى"),
            }),
            ("bsa-formula", "Body Surface Area Formulas", "معادلات مساحة سطح الجسم", new (string, string, string?)[]
            {
                ("MOSTELLER", "Mosteller", "موستيلر"),
                ("DUBOIS", "Du Bois", "دو بوا"),
                ("HAYCOCK", "Haycock", "هايكوك"),
                ("BOYD", "Boyd", "بويد"),
                ("GEHAN-GEORGE", "Gehan and George", "غيهان وجورج"),
            }),
            ("nutrition-component-type", "Nutrition Components", "مكونات التغذية", new (string, string, string?)[]
            {
                ("AMINO-ACID", "Amino acids", "الأحماض الأمينية"),
                ("DEXTROSE", "Dextrose", "الدكستروز"),
                ("LIPID", "Lipid emulsion", "مستحلب الدهون"),
                ("SODIUM", "Sodium", "الصوديوم"),
                ("POTASSIUM", "Potassium", "البوتاسيوم"),
                ("CALCIUM", "Calcium", "الكالسيوم"),
                ("MAGNESIUM", "Magnesium", "المغنيسيوم"),
                ("PHOSPHATE", "Phosphate", "الفوسفات"),
                ("CHLORIDE", "Chloride", "الكلوريد"),
                ("ACETATE", "Acetate", "الأسيتات"),
                ("TRACE-ELEMENTS", "Trace elements", "العناصر النزرة"),
                ("MULTIVITAMIN", "Multivitamins", "الفيتامينات المتعددة"),
                ("STERILE-WATER", "Sterile water", "ماء معقم"),
            }),
            ("medication-ingredient", "Medication Ingredients", "المكونات الدوائية", new (string, string, string?)[]
            {
                ("PARACETAMOL", "Paracetamol", "باراسيتامول"),
                ("IBUPROFEN", "Ibuprofen", "إيبوبروفين"),
                ("AMOXICILLIN", "Amoxicillin", "أموكسيسيلين"),
                ("CLAVULANIC-ACID", "Clavulanic acid", "حمض الكلافولانيك"),
                ("AZITHROMYCIN", "Azithromycin", "أزيثرومايسين"),
                ("CEFTRIAXONE", "Ceftriaxone", "سيفترياكسون"),
                ("CIPROFLOXACIN", "Ciprofloxacin", "سيبروفلوكساسين"),
                ("METRONIDAZOLE", "Metronidazole", "ميترونيدازول"),
                ("OMEPRAZOLE", "Omeprazole", "أوميبرازول"),
                ("METFORMIN", "Metformin", "ميتفورمين"),
                ("INSULIN-GLARGINE", "Insulin glargine", "إنسولين غلارجين"),
                ("ATORVASTATIN", "Atorvastatin", "أتورفاستاتين"),
                ("AMLODIPINE", "Amlodipine", "أملوديبين"),
                ("LISINOPRIL", "Lisinopril", "ليزينوبريل"),
                ("FUROSEMIDE", "Furosemide", "فوروسيميد"),
                ("WARFARIN", "Warfarin", "وارفارين"),
                ("ENOXAPARIN", "Enoxaparin", "إينوكسابارين"),
                ("MORPHINE", "Morphine", "مورفين"),
                ("FENTANYL", "Fentanyl", "فنتانيل"),
                ("MIDAZOLAM", "Midazolam", "ميدازولام"),
                ("ONDANSETRON", "Ondansetron", "أوندانسيترون"),
                ("HYDROCORTISONE", "Hydrocortisone", "هيدروكورتيزون"),
                ("SALBUTAMOL", "Salbutamol", "سالبوتامول"),
                ("SODIUM-CHLORIDE", "Sodium chloride", "كلوريد الصوديوم"),
                ("POTASSIUM-CHLORIDE", "Potassium chloride", "كلوريد البوتاسيوم"),
            }),
        };

        var existingCatalogs = await dbContext.ClinicalCatalogs.AsNoTracking()
            .Select(c => c.Code)
            .ToListAsync(cancellationToken);

        foreach (var (code, nameEn, nameAr, items) in catalogs)
        {
            Guid catalogId;
            if (!existingCatalogs.Contains(code))
            {
                var catalog = ClinicalCatalog.Create(code, nameEn, nameAr, null, isSystem: true);
                dbContext.ClinicalCatalogs.Add(catalog);
                catalogId = catalog.Id;
            }
            else
            {
                catalogId = await dbContext.ClinicalCatalogs.AsNoTracking()
                    .Where(c => c.Code == code)
                    .Select(c => c.Id)
                    .FirstAsync(cancellationToken);
            }

            var existingItemCodes = await dbContext.ClinicalCatalogItems.AsNoTracking()
                .Where(i => i.CatalogId == catalogId)
                .Select(i => i.Code)
                .ToListAsync(cancellationToken);

            var order = 0;
            foreach (var (itemCode, itemEn, itemAr) in items)
            {
                order += 10;
                if (existingItemCodes.Contains(itemCode))
                    continue;

                dbContext.ClinicalCatalogItems.Add(ClinicalCatalogItem.Create(
                    catalogId, itemCode, itemEn, itemAr, displayOrder: order));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
