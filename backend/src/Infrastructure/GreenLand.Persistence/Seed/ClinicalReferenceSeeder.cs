using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// Seeds the clinical reference foundation (structured-data policy): generic catalogs and the
/// five definition masters, bilingual, so the EMR is usable out of the box. Idempotent per row
/// (existing codes are never overwritten) — hospitals extend and localize from the Reference Data
/// admin screens; nothing here is ever hard-deleted.
/// </summary>
public static class ClinicalReferenceSeeder
{
    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        await SeedCatalogsAsync(dbContext, cancellationToken);
        await SeedVisitReasonsAsync(dbContext, cancellationToken);
        await SeedDiagnosesAsync(dbContext, cancellationToken);
        await SeedMedicationsAsync(dbContext, cancellationToken);
        await SeedLabTestsAsync(dbContext, cancellationToken);
        await SeedRadiologyStudiesAsync(dbContext, cancellationToken);
        await SeedProceduresAsync(dbContext, cancellationToken);
    }

    private static async Task SeedCatalogsAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        // catalogCode -> (nameEn, nameAr, items: (code, nameEn, nameAr))
        var catalogs = new (string Code, string NameEn, string NameAr, (string Code, string En, string? Ar)[] Items)[]
        {
            ("allergen", "Allergens", "مسببات الحساسية", new (string, string, string?)[]
            {
                ("PENICILLIN", "Penicillin", "بنسلين"), ("AMOXICILLIN", "Amoxicillin", "أموكسيسيلين"),
                ("CEPHALOSPORINS", "Cephalosporins", "سيفالوسبورينات"), ("SULFA", "Sulfa drugs", "أدوية السلفا"),
                ("ASPIRIN", "Aspirin", "أسبرين"), ("NSAIDS", "NSAIDs", "مضادات الالتهاب اللاستيرويدية"),
                ("CODEINE", "Codeine", "كودين"), ("MORPHINE", "Morphine", "مورفين"),
                ("TETRACYCLINE", "Tetracycline", "تتراسيكلين"), ("INSULIN", "Insulin", "أنسولين"),
                ("CONTRAST", "Contrast media", "مادة التباين"), ("IODINE", "Iodine", "يود"),
                ("LATEX", "Latex", "لاتكس"), ("PEANUTS", "Peanuts", "فول سوداني"),
                ("TREE-NUTS", "Tree nuts", "مكسرات"), ("EGGS", "Eggs", "بيض"),
                ("MILK", "Milk", "حليب"), ("SHELLFISH", "Shellfish", "محار وقشريات"),
                ("FISH", "Fish", "سمك"), ("SOY", "Soy", "صويا"),
                ("WHEAT", "Wheat / Gluten", "قمح / غلوتين"), ("BEE-VENOM", "Bee venom", "سم النحل"),
                ("DUST-MITES", "Dust mites", "عث الغبار"), ("POLLEN", "Pollen", "لقاح الأزهار"),
                ("PET-DANDER", "Pet dander", "وبر الحيوانات"),
            }),
            ("allergy-reaction", "Allergy Reactions", "أعراض التحسس", new (string, string, string?)[]
            {
                ("RASH", "Rash", "طفح جلدي"), ("URTICARIA", "Urticaria (hives)", "شرى"),
                ("ANGIOEDEMA", "Angioedema", "وذمة وعائية"), ("ANAPHYLAXIS", "Anaphylaxis", "صدمة تحسسية"),
                ("BRONCHOSPASM", "Bronchospasm", "تشنج قصبي"), ("DYSPNEA", "Shortness of breath", "ضيق نفس"),
                ("ITCHING", "Itching", "حكة"), ("SWELLING", "Swelling", "تورم"),
                ("NAUSEA", "Nausea", "غثيان"), ("VOMITING", "Vomiting", "تقيؤ"),
                ("DIARRHEA", "Diarrhea", "إسهال"), ("HYPOTENSION", "Hypotension", "هبوط ضغط"),
                ("RHINITIS", "Rhinitis", "التهاب الأنف"), ("CONJUNCTIVITIS", "Conjunctivitis", "التهاب الملتحمة"),
                ("DIZZINESS", "Dizziness", "دوخة"),
            }),
            // Where a visit is seen, as opposed to what the clinician is trained in. They line up most
            // of the time, which is why the codes match the specialty ones -- but a department is a
            // place with a board and a duty roster, and "show me today's orthopaedics visits" is a
            // question about the place.
            // Sites. Short, fixed, and previously retyped on every visit -- which is why any report
            // grouping by facility saw the same site under several spellings.
            ("facility", "Facilities", "المنشآت", new (string, string, string?)[]
            {
                ("MAIN", "Main Hospital", "المستشفى الرئيسي"),
                ("EMERGENCY", "Emergency Building", "مبنى الطوارئ"),
                ("OUTPATIENT", "Outpatient Centre", "مركز العيادات الخارجية"),
                ("SURGICAL", "Surgical Centre", "المركز الجراحي"),
                ("MATERNITY", "Maternity Hospital", "مستشفى الولادة"),
                ("DAYCARE", "Day Care Unit", "وحدة الرعاية النهارية"),
                ("REHAB", "Rehabilitation Centre", "مركز التأهيل"),
                ("DIALYSIS", "Dialysis Centre", "مركز غسيل الكلى"),
            }),
            ("department", "Clinical Departments", "الأقسام الطبية", new (string, string, string?)[]
            {
                ("ORTHO", "Orthopedics", "العظام"), ("INT-MED", "Internal Medicine", "الباطنية"),
                ("CARDIO", "Cardiology", "القلبية"), ("PEDS", "Pediatrics", "الأطفال"),
                ("OBGYN", "Obstetrics & Gynecology", "النسائية والتوليد"), ("EM", "Emergency", "الطوارئ"),
                ("ICU", "Intensive Care", "العناية الحثيثة"), ("GEN-SURG", "General Surgery", "الجراحة العامة"),
                ("NEURO", "Neurology", "الأعصاب"), ("DERMA", "Dermatology", "الجلدية"),
                ("PSYCH", "Psychiatry", "النفسية"), ("OPHTHA", "Ophthalmology", "العيون"),
                ("ENT", "Otolaryngology (ENT)", "الأنف والأذن والحنجرة"), ("URO", "Urology", "المسالك البولية"),
                ("NEPHRO", "Nephrology", "الكلى"), ("ONCO", "Oncology", "الأورام"),
                ("RADIO", "Radiology", "الأشعة"), ("PHYSIO", "Physiotherapy", "العلاج الطبيعي"),
                ("ENDO", "Endocrinology", "الغدد الصم والسكري"), ("DENTAL", "Dental", "الأسنان"),
                ("OUTPATIENT", "Outpatient Clinics", "العيادات الخارجية"),
            }),
            ("specialty", "Clinical Specialties", "التخصصات الطبية", new (string, string, string?)[]
            {
                ("INT-MED", "Internal Medicine", "باطنية"), ("CARDIO", "Cardiology", "قلبية"),
                ("PEDS", "Pediatrics", "أطفال"), ("ORTHO", "Orthopedics", "عظام"),
                ("OBGYN", "Obstetrics & Gynecology", "نسائية وتوليد"), ("EM", "Emergency Medicine", "طوارئ"),
                ("ICU", "Intensive Care", "عناية حثيثة"), ("GEN-SURG", "General Surgery", "جراحة عامة"),
                ("NEURO", "Neurology", "أعصاب"), ("DERMA", "Dermatology", "جلدية"),
                ("PSYCH", "Psychiatry", "نفسية"), ("OPHTHA", "Ophthalmology", "عيون"),
                ("ENT", "Otolaryngology (ENT)", "أنف وأذن وحنجرة"), ("URO", "Urology", "مسالك بولية"),
                ("NEPHRO", "Nephrology", "كلى"), ("ONCO", "Oncology", "أورام"),
                ("RADIO", "Radiology", "أشعة"), ("ANESTH", "Anesthesiology", "تخدير"),
                ("PHYSIO", "Physiotherapy", "علاج طبيعي"), ("ENDO", "Endocrinology", "غدد صم وسكري"),
            }),
            ("route", "Routes of Administration", "طرق إعطاء الدواء", new (string, string, string?)[]
            {
                ("PO", "Oral", "فموي"), ("IV", "Intravenous", "وريدي"),
                ("IM", "Intramuscular", "عضلي"), ("SC", "Subcutaneous", "تحت الجلد"),
                ("TOP", "Topical", "موضعي"), ("INH", "Inhalation", "استنشاق"),
                ("SL", "Sublingual", "تحت اللسان"), ("PR", "Rectal", "شرجي"),
                ("OPH", "Ophthalmic", "عيني"), ("OT", "Otic", "أذني"),
                ("NAS", "Nasal", "أنفي"), ("TD", "Transdermal", "عبر الجلد"),
            }),
            ("frequency", "Medication Frequencies", "تكرار الجرعات", new (string, string, string?)[]
            {
                ("OD", "Once daily", "مرة يوميًا"), ("BID", "Twice daily (BID)", "مرتين يوميًا"),
                ("TID", "Three times daily (TID)", "ثلاث مرات يوميًا"), ("QID", "Four times daily (QID)", "أربع مرات يوميًا"),
                ("Q4H", "Every 4 hours", "كل ٤ ساعات"), ("Q6H", "Every 6 hours", "كل ٦ ساعات"),
                ("Q8H", "Every 8 hours", "كل ٨ ساعات"), ("Q12H", "Every 12 hours", "كل ١٢ ساعة"),
                ("PRN", "As needed (PRN)", "عند الحاجة"), ("HS", "At bedtime", "عند النوم"),
                ("AC", "Before meals", "قبل الطعام"), ("WEEKLY", "Once weekly", "مرة أسبوعيًا"),
            }),
            ("dose-unit", "Dose Units", "وحدات الجرعة", new (string, string, string?)[]
            {
                ("MG", "mg", null), ("G", "g", null), ("MCG", "mcg", null), ("ML", "mL", null),
                ("L", "L", null), ("IU", "IU", null), ("UNITS", "units", "وحدات"),
                ("DROPS", "drops", "قطرات"), ("PUFFS", "puffs", "بخات"), ("TAB", "tablets", "أقراص"),
            }),
            ("unit-of-measure", "Units of Measure", "وحدات القياس", new (string, string, string?)[]
            {
                ("KG", "kg", null), ("G", "g", null), ("MG", "mg", null), ("MCG", "mcg", null),
                ("ML", "mL", null), ("L", "L", null), ("CM", "cm", null), ("MMHG", "mmHg", null),
                ("BPM", "bpm", null), ("CELSIUS", "°C", null), ("PERCENT", "%", null), ("MMOLL", "mmol/L", null),
            }),
            ("nursing-task-type", "Nursing Task Types", "أنواع مهام التمريض", new (string, string, string?)[]
            {
                ("REPOSITION", "Reposition patient (pressure care)", "تغيير وضعية المريض (العناية بنقاط الضغط)"),
                ("VITALS-CHECK", "Vital signs check", "قياس العلامات الحيوية"),
                ("GLUCOSE-CHECK", "Blood glucose check", "قياس سكر الدم"),
                ("WOUND-DRESSING", "Wound dressing change", "تغيير ضماد الجرح"),
                ("IV-SITE-CHECK", "IV cannula site check", "فحص موضع الكانيولا الوريدية"),
                ("CATHETER-CARE", "Urinary catheter care", "العناية بالقسطرة البولية"),
                ("FLUID-BALANCE", "Fluid balance review", "مراجعة توازن السوائل"),
                ("FALL-RISK-CHECK", "Fall-risk safety check", "فحص السلامة من خطر السقوط"),
                ("PAIN-REASSESS", "Pain reassessment", "إعادة تقييم الألم"),
                ("MOUTH-CARE", "Mouth care", "العناية بالفم"),
                ("HYGIENE", "Personal hygiene / bed bath", "النظافة الشخصية / الحمام في السرير"),
                ("MOBILISE", "Mobilise patient", "تحريك المريض ومساعدته على المشي"),
                ("SPECIMEN", "Collect specimen", "جمع عينة"),
                ("EDUCATION", "Patient / family education", "تثقيف المريض أو الأسرة"),
                ("OTHER", "Other nursing task", "مهمة تمريضية أخرى"),
            }),
            ("reason-task-cancellation", "Nursing Task Cancellation Reasons", "أسباب إلغاء مهام التمريض", new (string, string, string?)[]
            {
                ("NO-LONGER-NEEDED", "No longer clinically needed", "لم تعد ضرورية سريرياً"),
                ("PATIENT-OFF-WARD", "Patient off the ward", "المريض خارج القسم"),
                ("PATIENT-REFUSED", "Patient refused", "رفض المريض"),
                ("DUPLICATE", "Duplicate task", "مهمة مكررة"),
                ("ENTERED-IN-ERROR", "Created in error", "أُنشئت بالخطأ"),
                ("PATIENT-DISCHARGED", "Patient discharged", "خرج المريض"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("reason-entered-in-error", "Entered-in-Error Reasons", "أسباب الإدخال الخاطئ", new (string, string, string?)[]
            {
                ("WRONG-PATIENT", "Recorded on the wrong patient", "سُجّل على المريض الخطأ"),
                ("WRONG-VALUE", "Wrong value entered", "قيمة خاطئة"),
                ("WRONG-UNIT", "Wrong unit of measure", "وحدة قياس خاطئة"),
                ("WRONG-TIME", "Wrong date or time", "تاريخ أو وقت خاطئ"),
                ("DUPLICATE", "Duplicate entry", "إدخال مكرر"),
                ("DEVICE-ERROR", "Measurement device error", "خطأ في جهاز القياس"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("reason-cancellation", "Cancellation Reasons", "أسباب الإلغاء", new (string, string, string?)[]
            {
                ("PATIENT-REFUSED", "Patient refused", "رفض المريض"),
                ("DUPLICATE", "Duplicate entry", "إدخال مكرر"),
                ("ENTERED-IN-ERROR", "Entered in error", "أدخل بالخطأ"),
                ("CONDITION-CHANGED", "Clinical condition changed", "تغيرت الحالة السريرية"),
                ("NOT-INDICATED", "No longer indicated", "لم يعد له داعٍ"),
                ("PATIENT-UNAVAILABLE", "Patient unavailable", "المريض غير متوفر"),
                ("EQUIPMENT-UNAVAILABLE", "Equipment/service unavailable", "الخدمة غير متاحة"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("reason-appointment-cancellation", "Appointment Cancellation Reasons", "أسباب إلغاء المواعيد", new (string, string, string?)[]
            {
                ("PATIENT-REQUEST", "Patient request", "طلب المريض"),
                ("PATIENT-ILL", "Patient unwell / admitted elsewhere", "المريض مريض أو منوّم في مكان آخر"),
                ("PROVIDER-UNAVAILABLE", "Doctor unavailable", "الطبيب غير متاح"),
                ("CLINIC-CLOSED", "Clinic closed", "العيادة مغلقة"),
                ("RESCHEDULED", "Moved to another date", "نُقل لموعد آخر"),
                ("DUPLICATE", "Duplicate booking", "حجز مكرر"),
                ("ENTERED-IN-ERROR", "Entered in error", "أدخل بالخطأ"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("reason-charge-void", "Charge Void Reasons", "أسباب إلغاء الرسوم", new (string, string, string?)[]
            {
                ("ENTERED-IN-ERROR", "Entered in error", "أدخل بالخطأ"),
                ("DUPLICATE", "Duplicate charge", "رسوم مكررة"),
                ("NOT-PERFORMED", "Service not performed", "لم تُقدَّم الخدمة"),
                ("WAIVED", "Waived (exempt / charity)", "إعفاء"),
                ("PRICE-CORRECTION", "Price correction", "تصحيح السعر"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("reason-claim-rejection", "Insurance Claim Rejection Reasons", "أسباب رفض مطالبات التأمين", new (string, string, string?)[]
            {
                ("NOT-COVERED", "Service not covered by the plan", "الخدمة غير مشمولة بالتغطية"),
                ("NO-APPROVAL", "No prior approval", "لا توجد موافقة مسبقة"),
                ("NOT-ELIGIBLE", "Member not eligible on the service date", "المؤمَّن غير مستحق بتاريخ الخدمة"),
                ("LIMIT-EXCEEDED", "Benefit limit exceeded", "تجاوز سقف المنفعة"),
                ("DUPLICATE", "Duplicate claim", "مطالبة مكررة"),
                ("MISSING-DOCUMENTS", "Missing or incomplete documents", "مستندات ناقصة"),
                ("PRICE-DIFFERENCE", "Price above the contracted tariff", "السعر أعلى من التعرفة المتعاقد عليها"),
                ("MEDICAL-NECESSITY", "Not medically justified", "غير مبرر طبياً"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("clinic-room", "Clinic Rooms", "غرف العيادات", new (string, string, string?)[]
            {
                ("ROOM-1", "Clinic room 1", "عيادة 1"), ("ROOM-2", "Clinic room 2", "عيادة 2"),
                ("ROOM-3", "Clinic room 3", "عيادة 3"), ("ROOM-4", "Clinic room 4", "عيادة 4"),
                ("ROOM-5", "Clinic room 5", "عيادة 5"), ("ROOM-6", "Clinic room 6", "عيادة 6"),
                ("PROCEDURE", "Procedure room", "غرفة الإجراءات"), ("TRIAGE", "Triage", "الفرز"),
            }),
            ("reason-discontinuation", "Medication Discontinuation Reasons", "أسباب إيقاف الدواء", new (string, string, string?)[]
            {
                ("COMPLETED", "Course completed", "اكتملت المدة"),
                ("ADVERSE-REACTION", "Adverse reaction", "تفاعل عكسي"),
                ("INEFFECTIVE", "Ineffective", "غير فعال"),
                ("PATIENT-REQUEST", "Patient request", "طلب المريض"),
                ("INTERACTION", "Drug interaction", "تداخل دوائي"),
                ("CHANGED-THERAPY", "Changed to another therapy", "استبدال بعلاج آخر"),
                ("RENAL-ADJUSTMENT", "Renal/hepatic adjustment", "تعديل كلوي/كبدي"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("reason-transfer", "Transfer Reasons", "أسباب النقل", new (string, string, string?)[]
            {
                ("HIGHER-CARE", "Higher level of care", "مستوى رعاية أعلى"),
                ("LOWER-CARE", "Step-down care", "تخفيف مستوى الرعاية"),
                ("SPECIALTY-CARE", "Specialty care required", "بحاجة رعاية تخصصية"),
                ("BED-MANAGEMENT", "Bed management", "إدارة الأسرّة"),
                ("ISOLATION", "Isolation requirement", "متطلبات العزل"),
                ("PATIENT-REQUEST", "Patient request", "طلب المريض"),
            }),
            ("reason-referral", "Referral Reasons", "أسباب التحويل", new (string, string, string?)[]
            {
                ("SPECIALIST-OPINION", "Specialist opinion", "رأي اختصاصي"),
                ("PROCEDURE", "Procedure", "إجراء"),
                ("FOLLOW-UP", "Follow-up", "متابعة"),
                ("DIAGNOSTIC-EVAL", "Diagnostic evaluation", "تقييم تشخيصي"),
                ("SECOND-OPINION", "Second opinion", "رأي ثانٍ"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("reason-referral-rejection", "Referral Rejection Reasons", "أسباب رفض التحويل", new (string, string, string?)[]
            {
                ("NOT-APPROPRIATE", "Not clinically appropriate", "غير مناسب سريريًا"),
                ("INSUFFICIENT-INFO", "Insufficient information", "معلومات غير كافية"),
                ("NO-CAPACITY", "No capacity", "لا توجد سعة"),
                ("WRONG-SPECIALTY", "Wrong specialty", "تخصص غير صحيح"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("reason-amendment", "Record Amendment Reasons", "أسباب تعديل السجل", new (string, string, string?)[]
            {
                ("CORRECTION", "Correction of error", "تصحيح خطأ"),
                ("ADDITIONAL-INFO", "Additional information", "معلومات إضافية"),
                ("LATE-ENTRY", "Late entry", "إدخال متأخر"),
                ("CLARIFICATION", "Clarification", "توضيح"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("reason-alert-override", "Alert Override Reasons", "أسباب تجاوز التنبيه", new (string, string, string?)[]
            {
                ("BENEFIT-OUTWEIGHS", "Benefit outweighs risk", "الفائدة تفوق الخطر"),
                ("PATIENT-TOLERATED", "Previously tolerated", "تحمّله المريض سابقًا"),
                ("WILL-MONITOR", "Will monitor closely", "ستتم المراقبة عن قرب"),
                ("NOT-CLINICALLY-RELEVANT", "Not clinically relevant", "غير ذي دلالة سريرية"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("reason-break-glass", "Break-Glass Access Reasons", "أسباب الوصول الطارئ", new (string, string, string?)[]
            {
                ("EMERGENCY-CARE", "Emergency clinical care", "رعاية طارئة"),
                ("COVERING-PROVIDER", "Covering provider", "طبيب مناوب بديل"),
                ("CONSULT", "Requested consultation", "استشارة مطلوبة"),
                ("PATIENT-SAFETY", "Patient safety concern", "خطر على سلامة المريض"),
                ("OTHER", "Other (specify)", "أخرى (حدد)"),
            }),
            ("reason-not-administered", "Medication Not Administered Reasons", "أسباب عدم إعطاء الدواء", new (string, string, string?)[]
            {
                ("REFUSED", "Patient refused", "رفض المريض"),
                ("NPO", "Patient NPO", "المريض صائم"),
                ("HELD", "Held by clinical decision", "أوقف بقرار سريري"),
                ("UNAVAILABLE", "Medication unavailable", "الدواء غير متوفر"),
                ("OFF-UNIT", "Patient off unit", "المريض خارج القسم"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("wound-type", "Wound Types", "أنواع الجروح", new (string, string, string?)[]
            {
                ("PRESSURE", "Pressure injury", "قرحة ضغط"), ("SURGICAL", "Surgical wound", "جرح جراحي"),
                ("TRAUMATIC", "Traumatic wound", "جرح رضحي"), ("DIABETIC-ULCER", "Diabetic ulcer", "قرحة سكرية"),
                ("VENOUS-ULCER", "Venous ulcer", "قرحة وريدية"), ("ARTERIAL-ULCER", "Arterial ulcer", "قرحة شريانية"),
                ("BURN", "Burn", "حرق"), ("LACERATION", "Laceration", "تمزق جلدي"),
            }),
            ("wound-stage", "Wound Stages", "درجات الجرح", new (string, string, string?)[]
            {
                ("STAGE-1", "Stage I", "الدرجة الأولى"), ("STAGE-2", "Stage II", "الدرجة الثانية"),
                ("STAGE-3", "Stage III", "الدرجة الثالثة"), ("STAGE-4", "Stage IV", "الدرجة الرابعة"),
                ("UNSTAGEABLE", "Unstageable", "غير قابلة للتدريج"), ("DTI", "Deep tissue injury", "إصابة نسيج عميق"),
            }),
            ("relationship", "Family Relationships", "صلات القرابة", new (string, string, string?)[]
            {
                ("MOTHER", "Mother", "الأم"), ("FATHER", "Father", "الأب"),
                ("SIBLING", "Sibling", "أخ/أخت"), ("CHILD", "Child", "ابن/ابنة"),
                ("SPOUSE", "Spouse", "زوج/زوجة"), ("GRANDPARENT", "Grandparent", "جد/جدة"),
                ("AUNT-UNCLE", "Aunt / Uncle", "عم/عمة/خال/خالة"), ("COUSIN", "Cousin", "ابن/ابنة عم أو خال"),
                ("GUARDIAN", "Guardian", "وصي"), ("OTHER", "Other", "أخرى"),
            }),
            ("symptom", "Symptoms / Chief Complaints", "الأعراض والشكاوى", new (string, string, string?)[]
            {
                ("FEVER", "Fever", "حرارة"), ("COUGH", "Cough", "سعال"),
                ("CHEST-PAIN", "Chest pain", "ألم صدر"), ("ABD-PAIN", "Abdominal pain", "ألم بطن"),
                ("HEADACHE", "Headache", "صداع"), ("SOB", "Shortness of breath", "ضيق نفس"),
                ("VOMITING", "Vomiting", "تقيؤ"), ("DIARRHEA", "Diarrhea", "إسهال"),
                ("DIZZINESS", "Dizziness", "دوخة"), ("FATIGUE", "Fatigue", "تعب عام"),
                ("BACK-PAIN", "Back pain", "ألم ظهر"), ("SORE-THROAT", "Sore throat", "ألم حلق"),
                ("RASH", "Rash", "طفح جلدي"), ("PALPITATIONS", "Palpitations", "خفقان"),
                ("WEAKNESS", "Weakness", "ضعف"),
            }),
            ("marital-status", "Marital Statuses", "الحالة الاجتماعية", new (string, string, string?)[]
            {
                ("SINGLE", "Single", "أعزب"), ("MARRIED", "Married", "متزوج"),
                ("DIVORCED", "Divorced", "مطلق"), ("WIDOWED", "Widowed", "أرمل"),
                ("SEPARATED", "Separated", "منفصل"),
            }),
            ("nationality", "Nationalities", "الجنسيات", new (string, string, string?)[]
            {
                ("PS", "Palestinian", "فلسطيني"), ("JO", "Jordanian", "أردني"),
                ("SY", "Syrian", "سوري"), ("IQ", "Iraqi", "عراقي"),
                ("EG", "Egyptian", "مصري"), ("SA", "Saudi", "سعودي"),
                ("LB", "Lebanese", "لبناني"), ("YE", "Yemeni", "يمني"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("language", "Languages", "اللغات", new (string, string, string?)[]
            {
                ("AR", "Arabic", "العربية"), ("EN", "English", "الإنجليزية"),
                ("FR", "French", "الفرنسية"), ("TR", "Turkish", "التركية"),
                ("RU", "Russian", "الروسية"), ("UR", "Urdu", "الأردية"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("occupation", "Occupations", "المهن", new (string, string, string?)[]
            {
                ("STUDENT", "Student", "طالب"), ("TEACHER", "Teacher", "معلم"),
                ("ENGINEER", "Engineer", "مهندس"), ("HEALTHCARE", "Healthcare worker", "عامل صحي"),
                ("DRIVER", "Driver", "سائق"), ("FARMER", "Farmer", "مزارع"),
                ("MILITARY", "Military / Security", "عسكري / أمن"), ("HOMEMAKER", "Homemaker", "ربة منزل"),
                ("RETIRED", "Retired", "متقاعد"), ("UNEMPLOYED", "Unemployed", "غير موظف"),
                ("OTHER", "Other", "أخرى"),
            }),
            // Physiotherapy assessment (pain, examination, plan). Hospitals add their own from Reference Data.
            ("pain-character", "Pain Character", "طبيعة الألم", new (string, string, string?)[]
            {
                ("SHARP", "Sharp", "حاد"), ("DULL", "Dull", "كليل"), ("THROBBING", "Throbbing", "نابض"),
                ("BURNING", "Burning", "حارق"), ("CRAMPING", "Cramping", "تقلّصي"), ("ELECTRIC", "Electric", "كهربائي"),
                ("NUMBNESS", "Numbness", "خدر"), ("TINGLING", "Tingling", "تنميل"), ("PINS-NEEDLES", "Pins and needles", "وخز الإبر"),
                ("STABBING", "Stabbing", "طاعن"), ("ACHING", "Aching", "وجع مستمر"),
            }),
            ("pain-aggravating-factor", "Pain Aggravating Factors", "ما يزيد الألم", new (string, string, string?)[]
            {
                ("STAIRS", "Stairs", "الدرج"), ("SQUATTING", "Squatting", "القرفصاء"), ("PROLONGED-SITTING", "Prolonged sitting", "الجلوس الطويل"),
                ("PROLONGED-STANDING", "Prolonged standing", "الوقوف الطويل"), ("WALKING", "Walking", "المشي"), ("LIFTING", "Lifting", "حمل الأشياء"),
                ("BENDING", "Bending forward", "الانحناء للأمام"), ("OVERHEAD", "Overhead activity", "رفع اليد فوق الرأس"),
                ("MORNING", "On waking", "عند الاستيقاظ"), ("COLD", "Cold weather", "الطقس البارد"), ("COUGH-SNEEZE", "Coughing or sneezing", "السعال أو العطاس"),
            }),
            ("pain-easing-factor", "Pain Easing Factors", "ما يخفف الألم", new (string, string, string?)[]
            {
                ("REST", "Rest", "الراحة"), ("ICE", "Ice", "الثلج"), ("HEAT", "Heat", "الحرارة"), ("ANALGESIA", "Pain medication", "المسكّنات"),
                ("POSITION", "Change of position", "تغيير الوضعية"), ("MOVEMENT", "Gentle movement", "الحركة الخفيفة"),
                ("LYING", "Lying down", "الاستلقاء"), ("SUPPORT", "Brace or support", "الدعامة أو المشد"),
            }),
            ("pain-associated-symptom", "Pain Associated Symptoms", "أعراض مصاحبة للألم", new (string, string, string?)[]
            {
                ("STIFFNESS", "Stiffness", "تيبّس"), ("SWELLING", "Swelling", "تورّم"), ("LOCKING", "Locking", "انغلاق المفصل"),
                ("GIVING-WAY", "Giving way", "خذلان المفصل"), ("WEAKNESS", "Weakness", "ضعف"), ("NUMBNESS", "Numbness", "خدر"),
                ("CLICKING", "Clicking", "طقطقة"), ("INSTABILITY", "Instability", "عدم ثبات"), ("NIGHT-SWEATS", "Night sweats", "تعرّق ليلي"),
                ("WEIGHT-LOSS", "Unexplained weight loss", "نقص وزن غير مبرَّر"), ("BLADDER-BOWEL", "Bladder or bowel change", "تغيّر في المثانة أو الأمعاء"),
            }),
            ("posture-finding", "Posture and Symmetry Findings", "ملاحظات القوام والتماثل", new (string, string, string?)[]
            {
                ("SCOLIOSIS", "Scoliosis", "جنف"), ("KYPHOSIS", "Kyphosis", "حداب"), ("LORDOSIS", "Lordosis", "بزخ"),
                ("FLAT-BACK", "Flat back", "استقامة الظهر"), ("FORWARD-HEAD", "Forward head", "تقدّم الرأس"),
                ("SCAPULAR-WINGING", "Scapular winging", "لوح الكتف المجنّح"), ("SHOULDER-ASYMMETRY", "Shoulder asymmetry", "عدم تماثل الكتفين"),
                ("PELVIC-OBLIQUITY", "Pelvic obliquity / hip asymmetry", "ميلان الحوض / عدم تماثل الوركين"),
                ("GENU-VALGUM", "Genu valgum", "ركبة فحجاء"), ("GENU-VARUM", "Genu varum", "ركبة روحاء"),
                ("GENU-RECURVATUM", "Genu recurvatum", "فرط بسط الركبة"), ("FLAT-FOOT", "Flat foot", "قدم مسطحة"),
                ("MUSCLE-WASTING", "Muscle wasting", "ضمور عضلي"), ("ABNORMAL-GAIT", "Abnormal gait", "مشي غير طبيعي"),
            }),
            ("skin-finding", "Skin and Soft Tissue Findings", "ملاحظات الجلد والأنسجة", new (string, string, string?)[]
            {
                ("REDNESS", "Redness", "احمرار"), ("BRUISE", "Bruise", "كدمة"), ("SWELLING", "Swelling", "تورّم"),
                ("SCAR", "Scar", "ندبة"), ("OEDEMA", "Oedema", "وذمة"), ("WOUND", "Wound", "جرح"), ("SHINY-SKIN", "Shiny / trophic skin", "جلد لامع (تغيرات غذائية)"),
            }),
            ("special-test", "Special Tests", "الاختبارات الخاصة", new (string, string, string?)[]
            {
                // The code's prefix is the region the test examines; the chart suggests a pain site's tests from it.
                ("KNEE-LACHMAN", "Lachman", "اختبار لاكمان"), ("KNEE-ANT-DRAWER", "Anterior drawer (knee)", "الدرج الأمامي (الركبة)"),
                ("KNEE-POST-DRAWER", "Posterior drawer (knee)", "الدرج الخلفي (الركبة)"), ("KNEE-MCMURRAY", "McMurray", "ماكموري"),
                ("KNEE-VALGUS", "Valgus stress", "إجهاد الأروح"), ("KNEE-VARUS", "Varus stress", "إجهاد الأفحج"),
                ("KNEE-APLEY", "Apley compression", "ضغط آبلي"), ("KNEE-THESSALY", "Thessaly", "ثيساليا"),
                ("SHOULDER-NEER", "Neer impingement", "انحشار نير"), ("SHOULDER-HAWKINS", "Hawkins-Kennedy", "هوكنز-كينيدي"),
                ("SHOULDER-EMPTY-CAN", "Empty can", "العلبة الفارغة"), ("SHOULDER-SPEED", "Speed's", "اختبار سبيد"),
                ("SHOULDER-APPREHENSION", "Apprehension", "اختبار التوجّس"), ("SHOULDER-DROP-ARM", "Drop arm", "سقوط الذراع"),
                ("SPINE-SLR", "Straight leg raise", "رفع الساق المستقيمة"), ("SPINE-SLUMP", "Slump", "اختبار الانهيار"),
                ("SPINE-SPURLING", "Spurling", "سبيرلنغ"), ("SPINE-PRONE-INSTABILITY", "Prone instability", "عدم الثبات بالانبطاح"),
                ("HIP-FABER", "FABER (Patrick)", "فابر (باتريك)"), ("HIP-FADIR", "FADIR", "فادير"), ("HIP-THOMAS", "Thomas", "اختبار توماس"),
                ("HIP-TRENDELENBURG", "Trendelenburg", "ترندلنبرغ"), ("HIP-OBER", "Ober", "اختبار أوبر"),
                ("ANKLE-ANT-DRAWER", "Anterior drawer (ankle)", "الدرج الأمامي (الكاحل)"), ("ANKLE-TALAR-TILT", "Talar tilt", "إمالة الكاحل"),
                ("ANKLE-THOMPSON", "Thompson", "اختبار طومسون"), ("ELBOW-COZEN", "Cozen", "اختبار كوزن"), ("ELBOW-MILL", "Mill", "اختبار ميل"),
                ("ELBOW-GOLFER", "Golfer's elbow", "مرفق لاعب الغولف"), ("WRIST-PHALEN", "Phalen", "اختبار فالن"),
                ("WRIST-TINEL", "Tinel (wrist)", "تينيل (الرسغ)"), ("WRIST-FINKELSTEIN", "Finkelstein", "فينكلشتاين"),
            }),
            ("physio-intervention", "Physiotherapy Interventions", "التدخلات العلاجية الطبيعية", new (string, string, string?)[]
            {
                ("THERAPEUTIC-EXERCISE", "Therapeutic exercise", "تمارين علاجية"), ("MANUAL-THERAPY", "Manual therapy", "علاج يدوي"),
                ("COLD", "Cold therapy", "علاج بالبرودة"), ("HEAT", "Heat therapy", "علاج بالحرارة"), ("TENS", "TENS", "تحفيز كهربائي عبر الجلد (TENS)"),
                ("ULTRASOUND", "Therapeutic ultrasound", "موجات فوق صوتية علاجية"), ("SHOCKWAVE", "Shockwave therapy", "علاج بالموجات التصادمية"),
                ("GAIT-TRAINING", "Gait training", "تدريب المشي"), ("BALANCE-TRAINING", "Balance training", "تدريب التوازن"),
                ("TAPING", "Taping", "التثبيت اللاصق"), ("HYDROTHERAPY", "Hydrotherapy", "العلاج المائي"),
                ("EDUCATION", "Patient education", "تثقيف المريض"), ("ORTHOSIS", "Orthosis / brace fitting", "تركيب جبيرة أو دعامة"),
            }),
            ("home-exercise", "Home Exercises", "التمارين المنزلية", new (string, string, string?)[]
            {
                ("QUAD-SET", "Quadriceps setting", "شدّ العضلة الرباعية"), ("SLR", "Straight leg raise", "رفع الساق مستقيمة"),
                ("HEEL-SLIDE", "Heel slides", "انزلاق الكعب"), ("TOWEL-KNEE-FLEX", "Knee flexion with towel", "ثني الركبة بالمنشفة"),
                ("BRIDGING", "Bridging", "الجسر"), ("CLAMSHELL", "Clamshell", "تمرين الصدفة"), ("CALF-RAISE", "Calf raises", "رفع الكعبين"),
                ("ANKLE-PUMPS", "Ankle pumps", "ضخ الكاحل"), ("PENDULUM", "Pendulum (shoulder)", "تمرين البندول (الكتف)"),
                ("WALL-SLIDE", "Wall slides (shoulder)", "انزلاق الذراع على الحائط"), ("CHIN-TUCK", "Chin tucks", "سحب الذقن"),
                ("PELVIC-TILT", "Pelvic tilt", "إمالة الحوض"), ("CAT-CAMEL", "Cat-camel", "القط والجمل"), ("SINGLE-LEG-STANCE", "Single-leg stance", "الوقوف على رجل واحدة"),
            }),
            ("city", "Cities", "المدن", new (string, string, string?)[]
            {
                ("JERUSALEM", "Jerusalem", "القدس"), ("RAMALLAH", "Ramallah", "رام الله"),
                ("AL-BIREH", "Al-Bireh", "البيرة"), ("NABLUS", "Nablus", "نابلس"),
                ("HEBRON", "Hebron", "الخليل"), ("BETHLEHEM", "Bethlehem", "بيت لحم"),
                ("JENIN", "Jenin", "جنين"), ("TULKARM", "Tulkarm", "طولكرم"),
                ("QALQILYA", "Qalqilya", "قلقيلية"), ("SALFIT", "Salfit", "سلفيت"),
                ("TUBAS", "Tubas", "طوباس"), ("JERICHO", "Jericho", "أريحا"),
                ("BEIT-JALA", "Beit Jala", "بيت جالا"), ("BEIT-SAHOUR", "Beit Sahour", "بيت ساحور"),
                ("YATTA", "Yatta", "يطا"), ("DURA", "Dura", "دورا"),
                ("HALHUL", "Halhul", "حلحول"), ("GAZA", "Gaza", "غزة"),
                ("JABALIA", "Jabalia", "جباليا"), ("BEIT-LAHIA", "Beit Lahia", "بيت لاهيا"),
                ("BEIT-HANOUN", "Beit Hanoun", "بيت حانون"), ("DEIR-AL-BALAH", "Deir al-Balah", "دير البلح"),
                ("KHAN-YUNIS", "Khan Yunis", "خانيونس"), ("RAFAH", "Rafah", "رفح"),
            }),
            ("io-category", "Intake / Output Categories", "فئات المدخول والمخرجات", new (string, string, string?)[]
            {
                ("IN-ORAL", "Oral intake", "مدخول فموي"), ("IN-IV", "IV fluids", "سوائل وريدية"),
                ("IN-TUBE", "Tube feeding", "تغذية أنبوبية"), ("IN-MED", "Medication fluids", "سوائل دوائية"),
                ("IN-BLOOD", "Blood products", "مشتقات الدم"),
                ("OUT-URINE", "Urine", "بول"), ("OUT-DRAIN", "Drain", "مفجّر"),
                ("OUT-EMESIS", "Vomiting", "تقيؤ"), ("OUT-STOOL", "Stool", "براز"),
                ("OUT-OTHER", "Other output", "مخرجات أخرى"),
            }),
            // ACVPU, not AVPU. NEWS2 scores new confusion or delirium the same 3 points as
            // responding only to voice, and a scale without a "C" gives a newly delirious patient
            // the same consciousness score as a fully alert one.
            ("consciousness-level", "Consciousness Levels (ACVPU)", "مستويات الوعي", new (string, string, string?)[]
            {
                ("ALERT", "Alert", "واعٍ"), ("CONFUSION", "New confusion or delirium", "تخليط ذهني جديد"),
                ("VOICE", "Responds to voice", "يستجيب للصوت"),
                ("PAIN", "Responds to pain", "يستجيب للألم"), ("UNRESPONSIVE", "Unresponsive", "لا يستجيب"),
            }),
            ("assessment-type", "Assessment Instruments", "أدوات التقييم", new (string, string, string?)[]
            {
                ("MORSE-FALL", "Morse Fall Risk", "مقياس مورس للسقوط"),
                ("BRADEN", "Braden Pressure Injury Risk", "مقياس برادن لقرح الضغط"),
                ("PAIN-NRS", "Pain (Numeric Rating Scale)", "مقياس الألم الرقمي"),
                ("GCS", "Glasgow Coma Scale", "مقياس غلاسكو للوعي"),
                ("NEWS2", "National Early Warning Score 2", "مقياس الإنذار المبكر"),
                ("MUST", "Malnutrition Screening (MUST)", "فحص سوء التغذية"),
                ("TRIAGE-CTAS", "Triage Acuity (CTAS)", "فرز الطوارئ"),
            }),
            ("vaccine", "Vaccines", "المطاعيم", new (string, string, string?)[]
            {
                ("BCG", "BCG", "السل"), ("HEPB", "Hepatitis B", "التهاب الكبد ب"),
                ("DTP", "DTP", "الثلاثي البكتيري"), ("POLIO", "Polio", "شلل الأطفال"),
                ("MMR", "MMR", "الثلاثي الفيروسي"), ("INFLUENZA", "Influenza", "الإنفلونزا"),
                ("COVID19", "COVID-19", "كوفيد-١٩"), ("PNEUMO", "Pneumococcal", "المكورات الرئوية"),
                ("ROTA", "Rotavirus", "فيروس الروتا"), ("VARICELLA", "Varicella", "جدري الماء"),
            }),
            ("device-type", "Device / Implant Types", "أنواع الأجهزة والزرعات", new (string, string, string?)[]
            {
                ("PACEMAKER", "Pacemaker", "ناظمة قلبية"), ("STENT", "Coronary stent", "دعامة قلبية"),
                ("HIP-PROSTHESIS", "Hip prosthesis", "مفصل ورك صناعي"), ("KNEE-PROSTHESIS", "Knee prosthesis", "مفصل ركبة صناعي"),
                ("IUD", "Intrauterine device", "لولب رحمي"), ("INSULIN-PUMP", "Insulin pump", "مضخة أنسولين"),
                ("COCHLEAR", "Cochlear implant", "زرعة قوقعة"), ("CENTRAL-LINE", "Central line", "قسطرة مركزية"),
            }),
            ("consent-type", "Consent Types", "أنواع الموافقات", new (string, string, string?)[]
            {
                ("GENERAL", "General treatment consent", "موافقة علاج عامة"),
                ("SURGERY", "Surgery consent", "موافقة جراحة"),
                ("ANESTHESIA", "Anesthesia consent", "موافقة تخدير"),
                ("PROCEDURE", "Procedure consent", "موافقة إجراء"),
                ("TRANSFUSION", "Blood transfusion consent", "موافقة نقل دم"),
                ("PRIVACY", "Privacy consent", "موافقة خصوصية"),
            }),
            ("therapeutic-class", "Therapeutic Classes", "التصنيفات العلاجية", new (string, string, string?)[]
            {
                ("ANTIBIOTIC-PENICILLIN", "Penicillins", "بنسلينات"),
                ("ANTIBIOTIC-CEPHALOSPORIN", "Cephalosporins", "سيفالوسبورينات"),
                ("ANTIBIOTIC-MACROLIDE", "Macrolides", "ماكروليدات"),
                ("ANTIBIOTIC-QUINOLONE", "Quinolones", "كينولونات"),
                ("ANTIBIOTIC-AMINOGLYCOSIDE", "Aminoglycosides", "أمينوغليكوزيدات"),
                ("ANALGESIC-NSAID", "NSAIDs", "مضادات الالتهاب غير الستيرويدية"),
                ("ANALGESIC-OPIOID", "Opioids", "أفيونيات"),
                ("ANALGESIC-PARACETAMOL", "Paracetamol", "باراسيتامول"),
                ("ANTICOAGULANT", "Anticoagulants", "مضادات التخثر"),
                ("ANTIPLATELET", "Antiplatelets", "مضادات الصفيحات"),
                ("ANTIHYPERTENSIVE-ACEI", "ACE inhibitors", "مثبطات الإنزيم المحول للأنجيوتنسين"),
                ("ANTIHYPERTENSIVE-ARB", "Angiotensin receptor blockers", "حاصرات مستقبل الأنجيوتنسين"),
                ("ANTIHYPERTENSIVE-BETABLOCKER", "Beta blockers", "حاصرات بيتا"),
                ("ANTIHYPERTENSIVE-CCB", "Calcium channel blockers", "حاصرات قنوات الكالسيوم"),
                ("DIURETIC", "Diuretics", "مدرات البول"),
                ("STATIN", "Statins", "ستاتينات"),
                ("ANTIDIABETIC-INSULIN", "Insulins", "أنسولينات"),
                ("ANTIDIABETIC-ORAL", "Oral antidiabetics", "خافضات السكر الفموية"),
                ("PPI", "Proton pump inhibitors", "مثبطات مضخة البروتون"),
                ("CORTICOSTEROID", "Corticosteroids", "كورتيكوستيرويدات"),
                ("ANTICONVULSANT", "Anticonvulsants", "مضادات الاختلاج"),
                ("ANTIPSYCHOTIC", "Antipsychotics", "مضادات الذهان"),
                ("ANTIDEPRESSANT-SSRI", "SSRIs", "مثبطات استرداد السيروتونين الانتقائية"),
                ("BENZODIAZEPINE", "Benzodiazepines", "بنزوديازيبينات"),
                ("BRONCHODILATOR", "Bronchodilators", "موسعات القصبات"),
                ("ANTIEMETIC", "Antiemetics", "مضادات القيء"),
                ("ANTICOAGULANT-LMWH", "Low molecular weight heparins", "هيبارينات منخفضة الوزن الجزيئي"),
                ("ANTIBIOTIC-NITROIMIDAZOLE", "Nitroimidazoles", "نيتروإيميدازولات"),
                ("ANTIBIOTIC-GLYCOPEPTIDE", "Glycopeptides", "غليكوببتيدات"),
                ("ANTIBIOTIC-CARBAPENEM", "Carbapenems", "كاربابينيمات"),
                ("ANTIFUNGAL", "Antifungals", "مضادات الفطريات"),
                ("ANTIVIRAL", "Antivirals", "مضادات الفيروسات"),
                ("IV-FLUID", "Intravenous fluids", "سوائل وريدية"),
                ("ELECTROLYTE", "Electrolyte concentrates", "مركّزات الشوارد"),
                ("ANTIHISTAMINE", "Antihistamines", "مضادات الهيستامين"),
                ("THYROID", "Thyroid agents", "أدوية الغدة الدرقية"),
                ("DIURETIC-LOOP", "Loop diuretics", "مدرات بول عروية"),
                ("DIURETIC-THIAZIDE", "Thiazide diuretics", "مدرات بول ثيازيدية"),
                ("DIURETIC-POTASSIUM-SPARING", "Potassium-sparing diuretics", "مدرات بول حافظة للبوتاسيوم"),
                ("NITRATE", "Nitrates", "نترات"),
                ("VITAMIN-MINERAL", "Vitamins and minerals", "فيتامينات ومعادن"),
                ("OTHER", "Other", "أخرى"),
            }),
            ("asa-classification", "ASA Physical Status", "التصنيف الفيزيائي ASA", new (string, string, string?)[]
            {
                ("ASA-1", "ASA I - healthy patient", "ASA I - مريض سليم"),
                ("ASA-2", "ASA II - mild systemic disease", "ASA II - مرض جهازي بسيط"),
                ("ASA-3", "ASA III - severe systemic disease", "ASA III - مرض جهازي شديد"),
                ("ASA-4", "ASA IV - severe systemic disease, constant threat to life", "ASA IV - مرض جهازي شديد يهدد الحياة"),
                ("ASA-5", "ASA V - moribund, not expected to survive without the operation", "ASA V - محتضر لا يتوقع بقاؤه دون العملية"),
                ("ASA-6", "ASA VI - declared brain-dead, organ donor", "ASA VI - وفاة دماغية، متبرع بالأعضاء"),
                ("ASA-1E", "ASA I E - emergency", "ASA I E - طارئ"),
                ("ASA-2E", "ASA II E - emergency", "ASA II E - طارئ"),
                ("ASA-3E", "ASA III E - emergency", "ASA III E - طارئ"),
                ("ASA-4E", "ASA IV E - emergency", "ASA IV E - طارئ"),
                ("ASA-5E", "ASA V E - emergency", "ASA V E - طارئ"),
            }),
            ("airway-assessment", "Airway Assessment", "تقييم المجرى الهوائي", new (string, string, string?)[]
            {
                ("MALLAMPATI-1", "Mallampati I", "مالامباتي I"),
                ("MALLAMPATI-2", "Mallampati II", "مالامباتي II"),
                ("MALLAMPATI-3", "Mallampati III", "مالامباتي III"),
                ("MALLAMPATI-4", "Mallampati IV", "مالامباتي IV"),
                ("LIMITED-MOUTH-OPENING", "Limited mouth opening", "فتح فم محدود"),
                ("LIMITED-NECK-EXTENSION", "Limited neck extension", "بسط رقبة محدود"),
                ("PREVIOUS-DIFFICULT-AIRWAY", "Previously documented difficult airway", "مجرى هوائي صعب موثق سابقا"),
                ("EDENTULOUS", "Edentulous", "بلا أسنان"),
                ("BEARD", "Beard", "لحية"),
                ("OBSTRUCTIVE-SLEEP-APNOEA", "Obstructive sleep apnoea", "انقطاع النفس الانسدادي النومي"),
            }),
            // What was found at a site, as opposed to where. Kept separate from diagnosis: a finding is
            // what the clinician can see or feel, and it may never become a coded diagnosis at all.
            ("finding-type", "Finding Types", "أنواع النتائج", new (string, string, string?)[]
            {
                ("FRACTURE", "Fracture", "كسر"), ("DISLOCATION", "Dislocation", "خلع"),
                ("SPRAIN", "Sprain", "التواء"), ("LACERATION", "Laceration", "جرح قطعي"),
                ("ABRASION", "Abrasion", "سحجة"), ("CONTUSION", "Contusion / bruise", "كدمة"),
                ("BURN", "Burn", "حرق"), ("SWELLING", "Swelling", "تورم"),
                ("PAIN", "Pain", "ألم"), ("TENDERNESS", "Tenderness", "إيلام بالجس"),
                ("DEFORMITY", "Deformity", "تشوه"), ("MASS", "Mass / lump", "كتلة"),
                ("RASH", "Rash", "طفح جلدي"), ("ULCER", "Ulcer", "قرحة"),
                ("PRESSURE-INJURY", "Pressure injury", "قرحة ضغط"), ("SCAR", "Scar", "ندبة"),
                ("SURGICAL-WOUND", "Surgical wound", "جرح جراحي"), ("AMPUTATION", "Amputation", "بتر"),
                ("NUMBNESS", "Numbness", "خدر"), ("WEAKNESS", "Weakness", "ضعف"),
                ("LIMITED-ROM", "Limited range of motion", "محدودية الحركة"),
                ("BLEEDING", "Bleeding", "نزف"), ("INFECTION", "Infection", "التهاب/إنتان"),
            }),
            // How far a joint or segment moves against its normal arc. Graded rather than measured in
            // degrees here: the intake screen records the clinician's grade; goniometry belongs to a
            // physiotherapy assessment of its own.
            ("range-of-motion", "Range of Motion", "مدى الحركة", new (string, string, string?)[]
            {
                ("FULL", "Full", "كامل"), ("MILD", "Mildly limited", "محدود بشكل خفيف"),
                ("MODERATE", "Moderately limited", "محدود بشكل متوسط"), ("SEVERE", "Severely limited", "محدود بشكل شديد"),
                ("NONE", "No movement", "لا توجد حركة"),
            }),
            ("anatomical-site", "Surgical Sites", "مواقع العمليات", new (string, string, string?)[]
            {
                ("HEAD", "Head", "الرأس"), ("NECK", "Neck", "الرقبة"),
                ("EYE", "Eye", "العين"), ("EAR", "Ear", "الأذن"),
                ("CHEST", "Chest", "الصدر"), ("BREAST", "Breast", "الثدي"),
                ("ABDOMEN", "Abdomen", "البطن"), ("PELVIS", "Pelvis", "الحوض"),
                ("SPINE", "Spine", "العمود الفقري"), ("SHOULDER", "Shoulder", "الكتف"),
                ("ARM", "Arm", "الذراع"), ("ELBOW", "Elbow", "المرفق"),
                ("FOREARM", "Forearm", "الساعد"), ("WRIST", "Wrist", "الرسغ"),
                ("HAND", "Hand", "اليد"), ("HIP", "Hip", "الورك"),
                ("THIGH", "Thigh", "الفخذ"), ("KNEE", "Knee", "الركبة"),
                ("LEG", "Leg", "الساق"), ("ANKLE", "Ankle", "الكاحل"),
                ("FOOT", "Foot", "القدم"), ("PERINEUM", "Perineum", "العجان"),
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

        await RetireSeededItemsAsync(dbContext, "city", RetiredCityCodes, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        await SeedFrequencyDefinitionsAsync(dbContext, cancellationToken);
    }

    /// <summary>The city list this seeder shipped before it was localized to Palestine.</summary>
    private static readonly string[] RetiredCityCodes =
    [
        "AMMAN", "ZARQA", "IRBID", "AQABA", "SALT", "MADABA",
        "JERASH", "KARAK", "MAFRAQ", "AJLOUN", "TAFILAH", "MAAN",
    ];

    /// <summary>
    /// Soft-deactivates rows an earlier version of this seeder created and no longer ships. Only rows
    /// nobody has touched since seeding (<c>UpdatedAt</c> null) are retired, so this runs once per
    /// database: the deactivation itself stamps <c>UpdatedAt</c>, and an administrator who
    /// re-activates a row from the Reference Data screens keeps it active. Patients that already
    /// reference a retired city keep the reference and its text snapshot.
    /// </summary>
    private static async Task RetireSeededItemsAsync(
        ApplicationDbContext dbContext, string catalogCode, string[] itemCodes, CancellationToken cancellationToken)
    {
        var stale = await dbContext.ClinicalCatalogItems
            .Where(i => i.IsActive && i.UpdatedAt == null && itemCodes.Contains(i.Code)
                && dbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == catalogCode))
            .ToListAsync(cancellationToken);

        foreach (var item in stale)
            item.Deactivate();
    }

    /// <summary>
    /// What each seeded frequency actually means, so a per-day dose limit can be evaluated instead of
    /// reported as unevaluable (spec §20; HIS-105). Without these rows the catalogue is a list of
    /// labels: "TID" tells a dose check nothing.
    ///
    /// <para>
    /// Two of the twelve are deliberately left without a definition, and that is the interesting
    /// part. <c>HS</c> ("at bedtime") is once a day and is defined. <c>AC</c> ("before meals") is
    /// <em>not</em>: it is three times a day in a hospital that serves three meals and two in one
    /// that serves two, so the number belongs to the facility and not to this seeder. <c>PRN</c> is
    /// as-needed with no ceiling in the catalogue, because the safe maximum depends on the medicine.
    /// Both appear in the unmapped-frequency report until somebody who knows fills them in, which is
    /// the whole point of having the report.
    /// </para>
    /// </summary>
    private static async Task SeedFrequencyDefinitionsAsync(
        ApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        // code -> administrations per cycle, cycle hours
        var definitions = new (string Code, int PerCycle, int CycleHours)[]
        {
            ("OD", 1, 24),
            ("BID", 2, 24),
            ("TID", 3, 24),
            ("QID", 4, 24),
            ("Q4H", 1, 4),
            ("Q6H", 1, 6),
            ("Q8H", 1, 8),
            ("Q12H", 1, 12),
            ("HS", 1, 24),
            ("WEEKLY", 1, 24 * 7),
        };

        var catalogId = await dbContext.ClinicalCatalogs.AsNoTracking()
            .Where(c => c.Code == "frequency")
            .Select(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (catalogId == Guid.Empty)
            return;

        var items = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => i.CatalogId == catalogId)
            .Select(i => new { i.Id, i.Code })
            .ToListAsync(cancellationToken);

        var already = await dbContext.FrequencyDefinitions.AsNoTracking()
            .Select(f => f.ClinicalCatalogItemId)
            .ToListAsync(cancellationToken);

        foreach (var (code, perCycle, cycleHours) in definitions)
        {
            var item = items.FirstOrDefault(i => i.Code == code);

            if (item is null || already.Contains(item.Id))
                continue;

            dbContext.FrequencyDefinitions.Add(
                FrequencyDefinition.Create(item.Id, perCycle, cycleHours));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Why patients come in, grouped by the department that sees them. Seeded separately from the
    /// flat catalogs because this is the one place hierarchy carries meaning (policy §33): the
    /// parent item is the department, its children are that department's reasons, and the lookup
    /// asks for one department's children -- so a physiotherapist is never offered an obstetric
    /// reason, and "what was this patient admitted for" becomes a question a query can answer.
    ///
    /// The parent codes deliberately match the "department" catalog codes. That is the join between
    /// "which department is this visit for" and "what it can be for".
    /// </summary>
    private static async Task SeedVisitReasonsAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        // (departmentCode, departmentEn, departmentAr, reasons: (code, en, ar))
        var groups = new (string Code, string En, string Ar, (string Code, string En, string Ar)[] Reasons)[]
        {
            ("ORTHO", "Orthopedics", "العظام", new[]
            {
                ("ORTHO-FRACTURE", "Fracture", "كسر"),
                ("ORTHO-DISLOCATION", "Dislocation", "خلع"),
                ("ORTHO-LIGAMENT", "Ligament or tendon injury", "إصابة رباط أو وتر"),
                ("ORTHO-ARTHROPLASTY", "Joint replacement", "استبدال مفصل"),
                ("ORTHO-BACK-PAIN", "Back pain", "ألم الظهر"),
                ("ORTHO-ARTHRITIS", "Osteoarthritis", "خشونة المفاصل"),
            }),
            ("PHYSIO", "Physiotherapy", "العلاج الطبيعي", new[]
            {
                ("PHYSIO-POST-OP", "Post-operative rehabilitation", "تأهيل بعد العملية"),
                ("PHYSIO-POST-FRACTURE", "Post-fracture rehabilitation", "تأهيل بعد الكسر"),
                ("PHYSIO-STROKE", "Stroke rehabilitation", "تأهيل بعد الجلطة الدماغية"),
                ("PHYSIO-BACK-PAIN", "Low back pain", "ألم أسفل الظهر"),
                ("PHYSIO-SPORTS", "Sports injury rehabilitation", "تأهيل إصابة رياضية"),
                ("PHYSIO-GAIT", "Gait and balance training", "تدريب المشي والتوازن"),
            }),
            ("CARDIO", "Cardiology", "القلبية", new[]
            {
                ("CARDIO-CHEST-PAIN", "Chest pain", "ألم في الصدر"),
                ("CARDIO-HEART-FAILURE", "Heart failure", "قصور القلب"),
                ("CARDIO-ARRHYTHMIA", "Arrhythmia", "اضطراب نظم القلب"),
                ("CARDIO-HTN", "Hypertension follow-up", "متابعة ارتفاع ضغط الدم"),
                ("CARDIO-POST-MI", "Post-infarction follow-up", "متابعة بعد احتشاء القلب"),
            }),
            ("PEDS", "Pediatrics", "الأطفال", new[]
            {
                ("PEDS-FEVER", "Fever", "حرارة"),
                ("PEDS-VACCINATION", "Vaccination", "تطعيم"),
                ("PEDS-GROWTH", "Growth and development check", "متابعة النمو والتطور"),
                ("PEDS-RESPIRATORY", "Respiratory infection", "التهاب تنفسي"),
                ("PEDS-DEHYDRATION", "Diarrhoea and dehydration", "إسهال وجفاف"),
            }),
            ("OBGYN", "Obstetrics & Gynecology", "النسائية والتوليد", new[]
            {
                ("OBGYN-ANTENATAL", "Antenatal care", "متابعة الحمل"),
                ("OBGYN-DELIVERY", "Labour and delivery", "المخاض والولادة"),
                ("OBGYN-MISCARRIAGE", "Miscarriage", "إجهاض"),
                ("OBGYN-BLEEDING", "Abnormal uterine bleeding", "نزيف رحمي غير طبيعي"),
                ("OBGYN-FAMILY-PLANNING", "Family planning", "تنظيم الأسرة"),
            }),
            ("EM", "Emergency", "الطوارئ", new[]
            {
                ("EM-TRAUMA", "Trauma or accident", "رضح أو حادث"),
                ("EM-CHEST-PAIN", "Chest pain", "ألم في الصدر"),
                ("EM-BREATHING", "Difficulty breathing", "ضيق تنفس"),
                ("EM-POISONING", "Poisoning or overdose", "تسمم أو جرعة زائدة"),
                ("EM-SEVERE-PAIN", "Severe pain", "ألم شديد"),
            }),
            ("ICU", "Intensive Care", "العناية الحثيثة", new[]
            {
                ("ICU-RESP-FAILURE", "Respiratory failure", "فشل تنفسي"),
                ("ICU-SEPSIS", "Sepsis or septic shock", "إنتان أو صدمة إنتانية"),
                ("ICU-POST-OP", "Post-operative monitoring", "مراقبة بعد العملية"),
                ("ICU-MULTI-ORGAN", "Multi-organ failure", "فشل أعضاء متعدد"),
                ("ICU-HEAD-INJURY", "Severe head injury", "إصابة رأس شديدة"),
            }),
            ("NEURO", "Neurology", "الأعصاب", new[]
            {
                ("NEURO-STROKE", "Stroke", "جلطة دماغية"),
                ("NEURO-SEIZURE", "Seizure", "نوبة تشنج"),
                ("NEURO-HEADACHE", "Headache", "صداع"),
                ("NEURO-NEUROPATHY", "Peripheral neuropathy", "اعتلال أعصاب طرفية"),
                ("NEURO-MS", "Multiple sclerosis follow-up", "متابعة التصلب اللويحي"),
            }),
            ("DERMA", "Dermatology", "الجلدية", new[]
            {
                ("DERMA-RASH", "Rash", "طفح جلدي"),
                ("DERMA-INFECTION", "Skin infection", "التهاب جلدي"),
                ("DERMA-ACNE", "Acne", "حب الشباب"),
                ("DERMA-ULCER", "Chronic wound or ulcer", "جرح أو قرحة مزمنة"),
                ("DERMA-LESION", "Skin lesion assessment", "تقييم آفة جلدية"),
            }),
            ("PSYCH", "Psychiatry", "النفسية", new[]
            {
                ("PSYCH-DEPRESSION", "Depression", "اكتئاب"),
                ("PSYCH-ANXIETY", "Anxiety", "قلق"),
                ("PSYCH-PSYCHOSIS", "Psychosis", "ذهان"),
                ("PSYCH-SUBSTANCE", "Substance use", "تعاطي مواد"),
                ("PSYCH-MED-REVIEW", "Medication review", "مراجعة الأدوية"),
            }),
            ("OPHTHA", "Ophthalmology", "العيون", new[]
            {
                ("OPHTHA-CATARACT", "Cataract", "الساد"),
                ("OPHTHA-VISION-LOSS", "Vision loss", "فقدان البصر"),
                ("OPHTHA-INJURY", "Eye injury", "إصابة العين"),
                ("OPHTHA-GLAUCOMA", "Glaucoma follow-up", "متابعة الزرق"),
                ("OPHTHA-RETINOPATHY", "Diabetic retinopathy screening", "فحص اعتلال الشبكية السكري"),
            }),
            ("ENT", "Otolaryngology (ENT)", "الأنف والأذن والحنجرة", new[]
            {
                ("ENT-HEARING-LOSS", "Hearing loss", "ضعف السمع"),
                ("ENT-TONSILLITIS", "Tonsillitis", "التهاب اللوزتين"),
                ("ENT-SINUSITIS", "Sinusitis", "التهاب الجيوب الأنفية"),
                ("ENT-OBSTRUCTION", "Nasal obstruction", "انسداد الأنف"),
                ("ENT-VERTIGO", "Vertigo", "دوار"),
            }),
            ("URO", "Urology", "المسالك البولية", new[]
            {
                ("URO-RETENTION", "Urinary retention", "احتباس بولي"),
                ("URO-STONE", "Kidney or ureteric stone", "حصوة كلوية أو حالبية"),
                ("URO-UTI", "Urinary tract infection", "التهاب المسالك البولية"),
                ("URO-PROSTATE", "Prostate assessment", "تقييم البروستات"),
                ("URO-HAEMATURIA", "Blood in urine", "دم في البول"),
            }),
            ("NEPHRO", "Nephrology", "الكلى", new[]
            {
                ("NEPHRO-DIALYSIS", "Dialysis session", "جلسة غسيل كلى"),
                ("NEPHRO-AKI", "Acute kidney injury", "أذية كلوية حادة"),
                ("NEPHRO-CKD", "Chronic kidney disease follow-up", "متابعة مرض الكلى المزمن"),
                ("NEPHRO-TRANSPLANT", "Transplant follow-up", "متابعة زراعة الكلى"),
                ("NEPHRO-ELECTROLYTE", "Electrolyte disturbance", "اضطراب الشوارد"),
            }),
            ("ONCO", "Oncology", "الأورام", new[]
            {
                ("ONCO-CHEMO", "Chemotherapy session", "جلسة علاج كيماوي"),
                ("ONCO-RADIO-PLAN", "Radiotherapy planning", "تخطيط العلاج الإشعاعي"),
                ("ONCO-STAGING", "Staging work-up", "تحديد مرحلة الورم"),
                ("ONCO-FOLLOW-UP", "Oncology follow-up", "متابعة الأورام"),
                ("ONCO-PALLIATIVE", "Palliative care", "رعاية تلطيفية"),
            }),
            ("RADIO", "Radiology", "الأشعة", new[]
            {
                ("RADIO-DIAGNOSTIC", "Diagnostic imaging", "تصوير تشخيصي"),
                ("RADIO-GUIDED", "Image-guided procedure", "إجراء موجه بالصورة"),
                ("RADIO-CONTRAST", "Contrast study", "دراسة بالصبغة"),
                ("RADIO-SCREENING", "Screening study", "تصوير مسحي"),
            }),
            ("ENDO", "Endocrinology", "الغدد الصم والسكري", new[]
            {
                ("ENDO-DIABETES", "Diabetes follow-up", "متابعة السكري"),
                ("ENDO-THYROID", "Thyroid disorder", "اضطراب الغدة الدرقية"),
                ("ENDO-OBESITY", "Obesity management", "علاج السمنة"),
                ("ENDO-ADRENAL", "Adrenal disorder", "اضطراب الغدة الكظرية"),
                ("ENDO-GROWTH", "Growth disorder", "اضطراب النمو"),
            }),
            ("DENTAL", "Dental", "الأسنان", new[]
            {
                ("DENTAL-PAIN", "Toothache", "ألم أسنان"),
                ("DENTAL-EXTRACTION", "Extraction", "قلع"),
                ("DENTAL-RESTORATION", "Restoration or filling", "ترميم أو حشوة"),
                ("DENTAL-ORTHO", "Orthodontic follow-up", "متابعة تقويم"),
                ("DENTAL-SCALING", "Scaling and cleaning", "تنظيف وتقليح"),
            }),
            ("OUTPATIENT", "Outpatient Clinics", "العيادات الخارجية", new[]
            {
                ("OPD-CONSULT", "General consultation", "استشارة عامة"),
                ("OPD-CHRONIC", "Chronic disease follow-up", "متابعة مرض مزمن"),
                ("OPD-RESULTS", "Test results review", "مراجعة نتائج فحوصات"),
                ("OPD-REFERRAL", "Referral assessment", "تقييم إحالة"),
                ("OPD-CERTIFICATE", "Medical certificate", "تقرير طبي"),
            }),
            // Appended rather than inserted alongside their catalog neighbours: every other group's
            // DisplayOrder is a page position an existing test already pins, and these two were
            // simply missing (assessment gap), not reordered.
            ("INT-MED", "Internal Medicine", "الباطنية", new[]
            {
                ("INT-MED-FEVER", "Fever of unknown origin", "حرارة مجهولة السبب"),
                ("INT-MED-DIABETES", "Diabetes follow-up", "متابعة السكري"),
                ("INT-MED-HTN", "Hypertension follow-up", "متابعة ارتفاع ضغط الدم"),
                ("INT-MED-WEAKNESS", "Generalized weakness or fatigue", "ضعف أو تعب عام"),
                ("INT-MED-MULTI-MORBID", "Multiple chronic conditions", "أمراض مزمنة متعددة"),
            }),
            ("GEN-SURG", "General Surgery", "الجراحة العامة", new[]
            {
                ("GEN-SURG-ABD-PAIN", "Acute abdominal pain", "ألم بطن حاد"),
                ("GEN-SURG-HERNIA", "Hernia", "فتق"),
                ("GEN-SURG-GALLBLADDER", "Gallbladder disease", "مرض المرارة"),
                ("GEN-SURG-PRE-OP", "Pre-operative assessment", "تقييم قبل العملية"),
                ("GEN-SURG-POST-OP", "Post-operative follow-up", "متابعة بعد العملية"),
            }),
        };

        const string catalogCode = "visit-reason";

        var catalogId = await dbContext.ClinicalCatalogs.AsNoTracking()
            .Where(c => c.Code == catalogCode)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (catalogId is null)
        {
            var catalog = ClinicalCatalog.Create(
                catalogCode, "Visit Reasons", "أسباب الزيارة", null, isSystem: true);
            dbContext.ClinicalCatalogs.Add(catalog);
            catalogId = catalog.Id;
        }

        var existingItems = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => i.CatalogId == catalogId)
            .Select(i => new { i.Id, i.Code })
            .ToListAsync(cancellationToken);

        var idByCode = existingItems.ToDictionary(i => i.Code, i => i.Id);

        var groupOrder = 0;
        foreach (var (groupCode, groupEn, groupAr, reasons) in groups)
        {
            groupOrder += 10;

            if (!idByCode.TryGetValue(groupCode, out var parentId))
            {
                var parent = ClinicalCatalogItem.Create(
                    catalogId.Value, groupCode, groupEn, groupAr, displayOrder: groupOrder);
                dbContext.ClinicalCatalogItems.Add(parent);
                parentId = parent.Id;
                idByCode[groupCode] = parentId;
            }

            var reasonOrder = 0;
            foreach (var (reasonCode, reasonEn, reasonAr) in reasons)
            {
                reasonOrder += 10;

                if (idByCode.ContainsKey(reasonCode))
                    continue;

                dbContext.ClinicalCatalogItems.Add(ClinicalCatalogItem.Create(
                    catalogId.Value, reasonCode, reasonEn, reasonAr,
                    parentId: parentId, displayOrder: reasonOrder));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedDiagnosesAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        // (icd10Code, nameEn, nameAr)
        var rows = new (string Code, string En, string? Ar)[]
        {
            ("E11", "Type 2 diabetes mellitus", "السكري النوع الثاني"),
            ("E10", "Type 1 diabetes mellitus", "السكري النوع الأول"),
            ("I10", "Essential hypertension", "ارتفاع ضغط الدم"),
            ("J06.9", "Acute upper respiratory infection", "التهاب تنفسي علوي حاد"),
            ("J18.9", "Pneumonia, unspecified", "التهاب رئوي"),
            ("J45", "Asthma", "الربو"),
            ("J44", "Chronic obstructive pulmonary disease", "الانسداد الرئوي المزمن"),
            ("A09", "Gastroenteritis", "التهاب معدي معوي"),
            ("K21", "Gastro-esophageal reflux disease", "الارتجاع المعدي المريئي"),
            ("K29", "Gastritis", "التهاب المعدة"),
            ("K35", "Acute appendicitis", "التهاب الزائدة الحاد"),
            ("K80", "Cholelithiasis", "حصى المرارة"),
            ("N39.0", "Urinary tract infection", "التهاب المسالك البولية"),
            ("N20", "Renal calculus", "حصى الكلى"),
            ("N18", "Chronic kidney disease", "الفشل الكلوي المزمن"),
            ("I21", "Acute myocardial infarction", "احتشاء عضلة القلب الحاد"),
            ("I20", "Angina pectoris", "الذبحة الصدرية"),
            ("I50", "Heart failure", "قصور القلب"),
            ("I48", "Atrial fibrillation", "الرجفان الأذيني"),
            ("I63", "Cerebral infarction (stroke)", "السكتة الدماغية"),
            ("G40", "Epilepsy", "الصرع"),
            ("G43", "Migraine", "الشقيقة"),
            ("M54.5", "Low back pain", "ألم أسفل الظهر"),
            ("M17", "Osteoarthritis of knee", "خشونة الركبة"),
            ("M06", "Rheumatoid arthritis", "التهاب المفاصل الروماتويدي"),
            ("E78", "Dyslipidemia", "اضطراب شحوم الدم"),
            ("E03", "Hypothyroidism", "قصور الغدة الدرقية"),
            ("E05", "Hyperthyroidism", "فرط نشاط الغدة الدرقية"),
            ("D50", "Iron deficiency anemia", "فقر الدم بعوز الحديد"),
            ("D64.9", "Anemia, unspecified", "فقر الدم"),
            ("B34.9", "Viral infection, unspecified", "عدوى فيروسية"),
            ("A90", "Dengue fever", "حمى الضنك"),
            ("O80", "Normal delivery", "ولادة طبيعية"),
            ("O14", "Pre-eclampsia", "ما قبل الارتعاج"),
            ("O24.4", "Gestational diabetes", "سكري الحمل"),
            ("F32", "Depressive episode", "نوبة اكتئاب"),
            ("F41", "Anxiety disorder", "اضطراب القلق"),
            ("L03", "Cellulitis", "التهاب النسيج الخلوي"),
            ("S52", "Fracture of forearm", "كسر الساعد"),
            ("S82", "Fracture of lower leg", "كسر الساق"),
            ("S06", "Intracranial injury", "إصابة داخل الجمجمة"),
            ("T78.4", "Allergy, unspecified", "تحسس غير محدد"),
            ("R50.9", "Fever, unspecified", "حمى غير محددة"),
            ("R10.4", "Abdominal pain, unspecified", "ألم بطني غير محدد"),
            ("Z00.0", "General medical examination", "فحص طبي عام"),
        };

        var existing = await dbContext.DiagnosisDefinitions.AsNoTracking()
            .Select(d => d.Code)
            .ToListAsync(cancellationToken);

        foreach (var (code, en, ar) in rows)
        {
            var normalized = code.ToUpperInvariant();
            if (existing.Contains(normalized))
                continue;

            dbContext.DiagnosisDefinitions.Add(DiagnosisDefinition.Create(
                normalized, en, ar, standardCode: normalized, codingSystem: CodingSystems.Icd10, codingSystemVersion: "2019"));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The starter formulary. Every row now carries the three things that were missing and that
    /// silently disabled safety checks downstream:
    ///
    ///   - a therapeutic class, resolved against the "therapeutic-class" catalog. Class-level
    ///     interaction and cross-reactivity rules ("NSAIDs x anticoagulants") match on this, so
    ///     without it a hospital could load a correct knowledge base and still see no alerts.
    ///   - the controlled flag, which was left at its default: morphine and tramadol were recorded
    ///     as ordinary medicines.
    ///   - an RxNorm ingredient code, resolved from the NLM's public RxNav service. RxNorm is US
    ///     National Library of Medicine data in the public domain, so it can be shipped; ATC cannot
    ///     (WHO licences it), which is why the therapeutic class is this system's own catalog and
    ///     not an ATC code.
    ///
    /// Ringer's lactate has no RxNorm ingredient code because it is a multi-ingredient solution
    /// with no single ingredient concept — left null rather than guessed.
    /// </summary>
    private static async Task SeedMedicationsAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        var rows = new MedicationSeedRow[]
        {
            new("MED-AMOX500", "Amoxicillin 500 mg", "أموكسيسيلين ٥٠٠ ملغ", "Amoxicillin", "Capsule", "500 mg", "PO", "MG", false, false, "ANTIBIOTIC-PENICILLIN", "723"),
            new("MED-AUGM1G", "Amoxicillin/Clavulanate 1 g", "أوجمنتين ١ غ", "Amoxicillin/Clavulanate", "Tablet", "1 g", "PO", "MG", false, false, "ANTIBIOTIC-PENICILLIN", "19711"),
            new("MED-AZITH500", "Azithromycin 500 mg", "أزيثروميسين ٥٠٠ ملغ", "Azithromycin", "Tablet", "500 mg", "PO", "MG", false, false, "ANTIBIOTIC-MACROLIDE", "18631"),
            new("MED-CEFTRI1G", "Ceftriaxone 1 g", "سيفترياكسون ١ غ", "Ceftriaxone", "Injection", "1 g", "IV", "G", false, false, "ANTIBIOTIC-CEPHALOSPORIN", "2193"),
            new("MED-CIPRO500", "Ciprofloxacin 500 mg", "سيبروفلوكساسين ٥٠٠ ملغ", "Ciprofloxacin", "Tablet", "500 mg", "PO", "MG", false, false, "ANTIBIOTIC-QUINOLONE", "2551"),
            new("MED-METRO500", "Metronidazole 500 mg", "ميترونيدازول ٥٠٠ ملغ", "Metronidazole", "Tablet", "500 mg", "PO", "MG", false, false, "ANTIBIOTIC-NITROIMIDAZOLE", "6922"),
            new("MED-PARA500", "Paracetamol 500 mg", "باراسيتامول ٥٠٠ ملغ", "Paracetamol", "Tablet", "500 mg", "PO", "MG", false, false, "ANALGESIC-PARACETAMOL", "161"),
            new("MED-PARA1GIV", "Paracetamol 1 g IV", "باراسيتامول ١ غ وريدي", "Paracetamol", "Infusion", "1 g", "IV", "G", false, false, "ANALGESIC-PARACETAMOL", "161"),
            new("MED-IBU400", "Ibuprofen 400 mg", "إيبوبروفين ٤٠٠ ملغ", "Ibuprofen", "Tablet", "400 mg", "PO", "MG", false, false, "ANALGESIC-NSAID", "5640"),
            new("MED-DICLO75", "Diclofenac 75 mg", "ديكلوفيناك ٧٥ ملغ", "Diclofenac", "Injection", "75 mg", "IM", "MG", false, false, "ANALGESIC-NSAID", "3355"),
            new("MED-TRAMADOL50", "Tramadol 50 mg", "ترامادول ٥٠ ملغ", "Tramadol", "Capsule", "50 mg", "PO", "MG", false, true, "ANALGESIC-OPIOID", "10689"),
            new("MED-MORPH10", "Morphine 10 mg", "مورفين ١٠ ملغ", "Morphine", "Injection", "10 mg", "IV", "MG", true, true, "ANALGESIC-OPIOID", "7052"),
            new("MED-OMEP20", "Omeprazole 20 mg", "أوميبرازول ٢٠ ملغ", "Omeprazole", "Capsule", "20 mg", "PO", "MG", false, false, "PPI", "7646"),
            new("MED-METF500", "Metformin 500 mg", "ميتفورمين ٥٠٠ ملغ", "Metformin", "Tablet", "500 mg", "PO", "MG", false, false, "ANTIDIABETIC-ORAL", "6809"),
            new("MED-GLICLA80", "Gliclazide 80 mg", "غليكلازيد ٨٠ ملغ", "Gliclazide", "Tablet", "80 mg", "PO", "MG", false, false, "ANTIDIABETIC-ORAL", "4816"),
            new("MED-INS-R", "Insulin Regular 100 IU/mL", "أنسولين سريع", "Insulin human regular", "Injection", "100 IU/mL", "SC", "IU", true, false, "ANTIDIABETIC-INSULIN", "253182"),
            new("MED-INS-GLAR", "Insulin Glargine 100 IU/mL", "أنسولين غلارجين", "Insulin glargine", "Injection", "100 IU/mL", "SC", "IU", true, false, "ANTIDIABETIC-INSULIN", "274783"),
            new("MED-AMLO5", "Amlodipine 5 mg", "أملوديبين ٥ ملغ", "Amlodipine", "Tablet", "5 mg", "PO", "MG", false, false, "ANTIHYPERTENSIVE-CCB", "17767"),
            new("MED-LISIN10", "Lisinopril 10 mg", "ليزينوبريل ١٠ ملغ", "Lisinopril", "Tablet", "10 mg", "PO", "MG", false, false, "ANTIHYPERTENSIVE-ACEI", "29046"),
            new("MED-LOSAR50", "Losartan 50 mg", "لوسارتان ٥٠ ملغ", "Losartan", "Tablet", "50 mg", "PO", "MG", false, false, "ANTIHYPERTENSIVE-ARB", "52175"),
            new("MED-BISOP5", "Bisoprolol 5 mg", "بيسوبرولول ٥ ملغ", "Bisoprolol", "Tablet", "5 mg", "PO", "MG", false, false, "ANTIHYPERTENSIVE-BETABLOCKER", "19484"),
            new("MED-ATOR20", "Atorvastatin 20 mg", "أتورفاستاتين ٢٠ ملغ", "Atorvastatin", "Tablet", "20 mg", "PO", "MG", false, false, "STATIN", "83367"),
            new("MED-ASA100", "Aspirin 100 mg", "أسبرين ١٠٠ ملغ", "Acetylsalicylic acid", "Tablet", "100 mg", "PO", "MG", false, false, "ANTIPLATELET", "1191"),
            new("MED-CLOPI75", "Clopidogrel 75 mg", "كلوبيدوغريل ٧٥ ملغ", "Clopidogrel", "Tablet", "75 mg", "PO", "MG", false, false, "ANTIPLATELET", "32968"),
            new("MED-WARF5", "Warfarin 5 mg", "وارفارين ٥ ملغ", "Warfarin", "Tablet", "5 mg", "PO", "MG", true, false, "ANTICOAGULANT", "11289"),
            new("MED-ENOX40", "Enoxaparin 40 mg", "إينوكسابارين ٤٠ ملغ", "Enoxaparin", "Injection", "40 mg", "SC", "MG", true, false, "ANTICOAGULANT-LMWH", "67108"),
            new("MED-SALBU", "Salbutamol inhaler 100 mcg", "بخاخ سالبوتامول", "Salbutamol", "Inhaler", "100 mcg/puff", "INH", "PUFFS", false, false, "BRONCHODILATOR", "435"),
            new("MED-BUDES", "Budesonide inhaler 200 mcg", "بخاخ بوديزونيد", "Budesonide", "Inhaler", "200 mcg/puff", "INH", "PUFFS", false, false, "CORTICOSTEROID", "19831"),
            new("MED-PREDN5", "Prednisolone 5 mg", "بريدنيزولون ٥ ملغ", "Prednisolone", "Tablet", "5 mg", "PO", "MG", false, false, "CORTICOSTEROID", "8638"),
            new("MED-HYDROCORT100", "Hydrocortisone 100 mg", "هيدروكورتيزون ١٠٠ ملغ", "Hydrocortisone", "Injection", "100 mg", "IV", "MG", false, false, "CORTICOSTEROID", "5492"),
            new("MED-ONDAN4", "Ondansetron 4 mg", "أوندانسيترون ٤ ملغ", "Ondansetron", "Injection", "4 mg", "IV", "MG", false, false, "ANTIEMETIC", "26225"),
            new("MED-NS09", "Normal Saline 0.9% 500 mL", "محلول ملحي ٠٫٩٪", "Sodium chloride 0.9%", "Infusion", "500 mL", "IV", "ML", false, false, "IV-FLUID", "9863"),
            new("MED-RL", "Ringer's Lactate 500 mL", "رينغر لاكتات", "Ringer's lactate", "Infusion", "500 mL", "IV", "ML", false, false, "IV-FLUID", null),
            new("MED-D5W", "Dextrose 5% 500 mL", "دكستروز ٥٪", "Dextrose 5%", "Infusion", "500 mL", "IV", "ML", false, false, "IV-FLUID", "4850"),
            new("MED-KCL", "Potassium chloride 15% amp", "كلوريد البوتاسيوم", "Potassium chloride", "Injection", "15%", "IV", "ML", true, false, "ELECTROLYTE", "8591"),
        };

        var classes = await TherapeuticClassLookupAsync(dbContext, cancellationToken);

        var existing = await dbContext.MedicationDefinitions.AsNoTracking()
            .Select(m => m.Code)
            .ToListAsync(cancellationToken);

        foreach (var row in rows)
        {
            if (existing.Contains(row.Code))
                continue;

            classes.TryGetValue(row.TherapeuticClassCode, out var therapeuticClass);

            dbContext.MedicationDefinitions.Add(MedicationDefinition.Create(
                row.Code, row.En, row.Ar, row.Generic, brandName: null, row.Form, row.Strength,
                row.Route, row.Unit, row.HighAlert, row.IsControlled,
                synonymsCsv: null,
                standardCode: row.RxNormCode,
                codingSystem: row.RxNormCode is null ? null : CodingSystems.RxNorm,
                therapeuticClassItemId: therapeuticClass.Id == Guid.Empty ? null : therapeuticClass.Id,
                therapeuticClass: therapeuticClass.NameEn));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private sealed record MedicationSeedRow(
        string Code, string En, string? Ar, string Generic, string Form, string Strength,
        string Route, string Unit, bool HighAlert, bool IsControlled,
        string TherapeuticClassCode, string? RxNormCode);

    /// <summary>Therapeutic-class item code → (id, English name), so seed rows can name a class by code.</summary>
    private static async Task<Dictionary<string, (Guid Id, string? NameEn)>> TherapeuticClassLookupAsync(
        ApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        var catalogId = await dbContext.ClinicalCatalogs.AsNoTracking()
            .Where(c => c.Code == "therapeutic-class")
            .Select(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (catalogId == Guid.Empty)
            return new Dictionary<string, (Guid, string?)>(StringComparer.OrdinalIgnoreCase);

        return (await dbContext.ClinicalCatalogItems.AsNoTracking()
                .Where(i => i.CatalogId == catalogId)
                .Select(i => new { i.Code, i.Id, i.NameEn })
                .ToListAsync(cancellationToken))
            .ToDictionary(i => i.Code, i => (i.Id, (string?)i.NameEn), StringComparer.OrdinalIgnoreCase);
    }
    private static async Task SeedLabTestsAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        // (code, nameEn, nameAr, category, specimen, unit, low, high, loinc)
        var rows = new (string Code, string En, string? Ar, string Cat, string Spec, string? Unit, string? Low, string? High, string? Loinc)[]
        {
            ("CBC", "Complete Blood Count", "تعداد الدم الكامل", "Hematology", "Blood", null, null, null, "58410-2"),
            ("HGB", "Hemoglobin", "الهيموغلوبين", "Hematology", "Blood", "g/dL", "12", "17.5", "718-7"),
            ("WBC", "White Blood Cell Count", "كريات الدم البيضاء", "Hematology", "Blood", "10^9/L", "4", "11", "6690-2"),
            ("PLT", "Platelet Count", "الصفائح الدموية", "Hematology", "Blood", "10^9/L", "150", "450", "777-3"),
            ("ESR", "Erythrocyte Sedimentation Rate", "سرعة الترسيب", "Hematology", "Blood", "mm/hr", "0", "20", "4537-7"),
            ("PT", "Prothrombin Time", "زمن البروثرومبين", "Coagulation", "Blood", "sec", "11", "13.5", "5902-2"),
            ("INR", "INR", "النسبة المعيارية الدولية", "Coagulation", "Blood", null, "0.8", "1.2", "34714-6"),
            ("PTT", "Partial Thromboplastin Time", "زمن الثرومبوبلاستين الجزئي", "Coagulation", "Blood", "sec", "25", "35", "14979-9"),
            ("GLU-F", "Fasting Blood Glucose", "سكر صائم", "Chemistry", "Blood", "mg/dL", "70", "100", "1558-6"),
            ("GLU-R", "Random Blood Glucose", "سكر عشوائي", "Chemistry", "Blood", "mg/dL", "70", "140", "2345-7"),
            ("HBA1C", "Hemoglobin A1c", "السكر التراكمي", "Chemistry", "Blood", "%", "4", "5.6", "4548-4"),
            ("CREA", "Creatinine", "الكرياتينين", "Chemistry", "Blood", "mg/dL", "0.6", "1.3", "2160-0"),
            ("UREA", "Urea (BUN)", "اليوريا", "Chemistry", "Blood", "mg/dL", "7", "20", "3094-0"),
            ("NA", "Sodium", "الصوديوم", "Chemistry", "Blood", "mmol/L", "135", "145", "2951-2"),
            ("K", "Potassium", "البوتاسيوم", "Chemistry", "Blood", "mmol/L", "3.5", "5.1", "2823-3"),
            ("CL", "Chloride", "الكلورايد", "Chemistry", "Blood", "mmol/L", "98", "107", "2075-0"),
            ("CA", "Calcium", "الكالسيوم", "Chemistry", "Blood", "mg/dL", "8.5", "10.5", "17861-6"),
            ("ALT", "ALT (SGPT)", "إنزيم الكبد ALT", "Chemistry", "Blood", "U/L", "7", "56", "1742-6"),
            ("AST", "AST (SGOT)", "إنزيم الكبد AST", "Chemistry", "Blood", "U/L", "10", "40", "1920-8"),
            ("ALP", "Alkaline Phosphatase", "الفوسفاتاز القلوي", "Chemistry", "Blood", "U/L", "44", "147", "6768-6"),
            ("TBIL", "Total Bilirubin", "البيليروبين الكلي", "Chemistry", "Blood", "mg/dL", "0.1", "1.2", "1975-2"),
            ("ALB", "Albumin", "الألبومين", "Chemistry", "Blood", "g/dL", "3.4", "5.4", "1751-7"),
            ("TSH", "TSH", "الهرمون المنبه للدرقية", "Endocrinology", "Blood", "mIU/L", "0.4", "4.0", "3016-3"),
            ("FT4", "Free T4", "الثيروكسين الحر", "Endocrinology", "Blood", "ng/dL", "0.8", "1.8", "3024-7"),
            ("CRP", "C-Reactive Protein", "البروتين التفاعلي", "Immunology", "Blood", "mg/L", "0", "10", "1988-5"),
            ("TROP-I", "Troponin I", "التروبونين", "Cardiac", "Blood", "ng/mL", "0", "0.04", "10839-9"),
            ("CHOL", "Total Cholesterol", "الكوليسترول الكلي", "Lipids", "Blood", "mg/dL", "0", "200", "2093-3"),
            ("LDL", "LDL Cholesterol", "الكوليسترول الضار", "Lipids", "Blood", "mg/dL", "0", "130", "13457-7"),
            ("HDL", "HDL Cholesterol", "الكوليسترول النافع", "Lipids", "Blood", "mg/dL", "40", "60", "2085-9"),
            ("TG", "Triglycerides", "الدهون الثلاثية", "Lipids", "Blood", "mg/dL", "0", "150", "2571-8"),
            ("VITD", "Vitamin D (25-OH)", "فيتامين د", "Chemistry", "Blood", "ng/mL", "30", "100", "62292-8"),
            ("B12", "Vitamin B12", "فيتامين ب١٢", "Chemistry", "Blood", "pg/mL", "200", "900", "2132-9"),
            ("FERR", "Ferritin", "الفيريتين", "Hematology", "Blood", "ng/mL", "20", "250", "2276-4"),
            ("UA", "Uric Acid", "حمض اليوريك", "Chemistry", "Blood", "mg/dL", "3.5", "7.2", "3084-1"),
            ("URINALYSIS", "Urinalysis", "تحليل البول", "Urinalysis", "Urine", null, null, null, "24356-8"),
            ("URINE-CULT", "Urine Culture", "زراعة البول", "Microbiology", "Urine", null, null, null, "630-4"),
            ("BLOOD-CULT", "Blood Culture", "زراعة الدم", "Microbiology", "Blood", null, null, null, "600-7"),
        };

        var existing = await dbContext.LabTestDefinitions.AsNoTracking()
            .Select(l => l.Code)
            .ToListAsync(cancellationToken);

        foreach (var row in rows)
        {
            if (existing.Contains(row.Code))
                continue;

            dbContext.LabTestDefinitions.Add(LabTestDefinition.Create(
                row.Code, row.En, row.Ar, row.Cat, row.Spec, row.Unit, row.Low, row.High,
                standardCode: row.Loinc, codingSystem: row.Loinc is null ? null : CodingSystems.Loinc));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedRadiologyStudiesAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        // (code, nameEn, nameAr, modality, region, contrast)
        var rows = new (string Code, string En, string? Ar, string Modality, string Region, bool Contrast)[]
        {
            ("XR-CHEST", "Chest X-Ray", "أشعة صدر", "XR", "Chest", false),
            ("XR-ABD", "Abdominal X-Ray", "أشعة بطن", "XR", "Abdomen", false),
            ("XR-SPINE-L", "Lumbar Spine X-Ray", "أشعة فقرات قطنية", "XR", "Spine", false),
            ("XR-KNEE", "Knee X-Ray", "أشعة ركبة", "XR", "Knee", false),
            ("XR-HAND", "Hand X-Ray", "أشعة يد", "XR", "Hand", false),
            ("XR-PELVIS", "Pelvis X-Ray", "أشعة حوض", "XR", "Pelvis", false),
            ("CT-HEAD", "CT Head", "طبقي محوري للرأس", "CT", "Head", false),
            ("CT-HEAD-C", "CT Head with Contrast", "طبقي محوري للرأس مع صبغة", "CT", "Head", true),
            ("CT-CHEST", "CT Chest", "طبقي محوري للصدر", "CT", "Chest", false),
            ("CT-ABD-PELVIS", "CT Abdomen & Pelvis", "طبقي محوري بطن وحوض", "CT", "Abdomen", true),
            ("CT-ANGIO-PULM", "CT Pulmonary Angiogram", "تصوير أوعية رئوية طبقي", "CT", "Chest", true),
            ("MRI-BRAIN", "MRI Brain", "رنين مغناطيسي للدماغ", "MRI", "Head", false),
            ("MRI-SPINE-L", "MRI Lumbar Spine", "رنين فقرات قطنية", "MRI", "Spine", false),
            ("MRI-KNEE", "MRI Knee", "رنين ركبة", "MRI", "Knee", false),
            ("US-ABD", "Ultrasound Abdomen", "تصوير تلفزيوني للبطن", "US", "Abdomen", false),
            ("US-PELVIS", "Ultrasound Pelvis", "تصوير تلفزيوني للحوض", "US", "Pelvis", false),
            ("US-OB", "Obstetric Ultrasound", "تصوير تلفزيوني للحمل", "US", "Pelvis", false),
            ("US-THYROID", "Ultrasound Thyroid", "تصوير تلفزيوني للغدة الدرقية", "US", "Neck", false),
            ("US-DOPPLER-LL", "Doppler Lower Limbs", "دوبلر أطراف سفلية", "US", "Lower limb", false),
            ("ECHO", "Echocardiography", "تخطيط صدى القلب", "US", "Heart", false),
            ("MMG", "Mammography", "تصوير الثدي الشعاعي", "MMG", "Breast", false),
        };

        var existing = await dbContext.RadiologyStudyDefinitions.AsNoTracking()
            .Select(r => r.Code)
            .ToListAsync(cancellationToken);

        foreach (var row in rows)
        {
            if (existing.Contains(row.Code))
                continue;

            dbContext.RadiologyStudyDefinitions.Add(RadiologyStudyDefinition.Create(
                row.Code, row.En, row.Modality, row.Ar, row.Region, row.Contrast));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedProceduresAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        // (code, nameEn, nameAr, category, surgical, anesthesia, or, consent, duration)
        var rows = new (string Code, string En, string? Ar, string Cat, bool Surg, bool Anesth, bool Or, bool Consent, int? Duration)[]
        {
            ("PROC-APPEND", "Appendectomy", "استئصال الزائدة الدودية", "General Surgery", true, true, true, true, 60),
            ("PROC-LAP-APPEND", "Laparoscopic Appendectomy", "استئصال الزائدة بالمنظار", "General Surgery", true, true, true, true, 60),
            ("PROC-LAP-CHOLE", "Laparoscopic Cholecystectomy", "استئصال المرارة بالمنظار", "General Surgery", true, true, true, true, 90),
            ("PROC-HERNIA", "Inguinal Hernia Repair", "إصلاح فتق إربي", "General Surgery", true, true, true, true, 75),
            ("PROC-CS", "Cesarean Section", "ولادة قيصرية", "Obstetrics", true, true, true, true, 60),
            ("PROC-TONSIL", "Tonsillectomy", "استئصال اللوزتين", "ENT", true, true, true, true, 45),
            ("PROC-OGD", "Upper GI Endoscopy (OGD)", "تنظير المعدة", "Gastroenterology", false, true, false, true, 30),
            ("PROC-COLONO", "Colonoscopy", "تنظير القولون", "Gastroenterology", false, true, false, true, 45),
            ("PROC-BRONCH", "Bronchoscopy", "تنظير القصبات", "Pulmonology", false, true, false, true, 45),
            ("PROC-SUTURE", "Wound Suturing", "خياطة جرح", "Emergency", false, false, false, false, 30),
            ("PROC-DEBRIDE", "Wound Debridement", "تنضير جرح", "General Surgery", true, false, false, true, 45),
            ("PROC-CENTRAL-LINE", "Central Line Insertion", "تركيب قسطرة مركزية", "Critical Care", false, false, false, true, 30),
            ("PROC-CHEST-TUBE", "Chest Tube Insertion", "تركيب أنبوب صدري", "Emergency", false, false, false, true, 30),
            ("PROC-LP", "Lumbar Puncture", "بزل قطني", "Internal Medicine", false, false, false, true, 30),
            ("PROC-PARACENT", "Paracentesis", "بزل بطني", "Internal Medicine", false, false, false, true, 30),
            ("PROC-THORACENT", "Thoracentesis", "بزل صدري", "Internal Medicine", false, false, false, true, 30),
            ("PROC-CAST", "Cast Application", "تجبير", "Orthopedics", false, false, false, false, 30),
            ("PROC-JOINT-ASP", "Joint Aspiration", "بزل مفصل", "Orthopedics", false, false, false, true, 20),
            ("PROC-CIRCUM", "Circumcision", "ختان", "Urology", true, true, false, true, 20),
            ("PROC-CATARACT", "Cataract Surgery", "عملية الماء الأبيض", "Ophthalmology", true, true, true, true, 30),
            ("PROC-PCI", "Percutaneous Coronary Intervention", "قسطرة قلبية علاجية", "Cardiology", false, false, false, true, 90),
            ("PROC-DIALYSIS", "Hemodialysis Session", "جلسة غسيل كلى", "Nephrology", false, false, false, true, 240),
            ("PROC-TRANSFUSION", "Blood Transfusion", "نقل دم", "Internal Medicine", false, false, false, true, 120),
            ("PROC-INTUBATION", "Endotracheal Intubation", "تنبيب رغامي", "Critical Care", false, false, false, false, 15),
            ("PROC-FOLEY", "Urinary Catheter Insertion", "تركيب قسطرة بولية", "Nursing", false, false, false, false, 15),
        };

        var existing = await dbContext.ProcedureDefinitions.AsNoTracking()
            .Select(p => p.Code)
            .ToListAsync(cancellationToken);

        foreach (var row in rows)
        {
            if (existing.Contains(row.Code))
                continue;

            dbContext.ProcedureDefinitions.Add(ProcedureDefinition.Create(
                row.Code, row.En, row.Ar, row.Cat, specialty: null, row.Duration,
                row.Surg, row.Anesth, row.Or, row.Consent));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
