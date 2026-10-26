namespace GreenLand.Domain.Entities.Emr;

/// <summary>When in a rehabilitation episode an outcome measure was taken; admission and discharge are compared.</summary>
public enum OutcomeTimepoint
{
    Admission = 1,
    Interim = 2,
    Discharge = 3,
    FollowUp = 4,
}

public enum OutcomeInstrumentKind
{
    /// <summary>Every item is scored from a fixed set of options; the result is the sum.</summary>
    Scored = 1,

    /// <summary>A timed test repeated over trials; the result is the mean time in seconds.</summary>
    Timed = 2,

    /// <summary>
    /// Each item is graded on its own (Modified Ashworth: one grade per muscle group and side) and followed item by
    /// item across visits. Only the items examined are graded, and there is no total: adding grades of different
    /// muscles has no clinical meaning.
    /// </summary>
    Profile = 3,
}

/// <summary>How an interpretation band reads: good (green), caution (amber) or danger (red).</summary>
public enum OutcomeBandTone
{
    Good = 1,
    Caution = 2,
    Danger = 3,
}

/// <summary>A score and its description. <see cref="Display"/> is how the score is written when it is not the number itself (Ashworth 1+ is stored as 1.5).</summary>
public sealed record OutcomeOption(decimal Value, string LabelEn, string LabelAr, string? Display = null);

/// <summary>A coded qualifier recorded with an item, unscored (FIM: walk or wheelchair, auditory or visual, ...).</summary>
public sealed record OutcomeMode(string Code, string LabelEn, string LabelAr);

public sealed record OutcomeItem(
    string Code, string NameEn, string NameAr, IReadOnlyList<OutcomeOption> Options, IReadOnlyList<OutcomeMode>? Modes = null,
    string? HintEn = null, string? HintAr = null);

public sealed record OutcomeSection(string Code, string NameEn, string NameAr, IReadOnlyList<OutcomeItem> Items);

public sealed record OutcomeSubscore(string Code, string NameEn, string NameAr, IReadOnlyList<string> ItemCodes);

/// <summary>Half-open range: <c>From &lt;= result &lt; Below</c> (no upper bound when <see cref="Below"/> is null).</summary>
public sealed record OutcomeBand(
    string Code, decimal From, decimal? Below, string RangeLabel, string LabelEn, string LabelAr, OutcomeBandTone Tone);

/// <summary>An unscored choice recorded with the whole measure (TUG: the walking aid used).</summary>
public sealed record OutcomeContextChoice(string LabelEn, string LabelAr, IReadOnlyList<OutcomeMode> Options);

public sealed record OutcomeTimedTest(int Trials, decimal MaxSeconds);

/// <summary>
/// A standardized outcome measure, fixed in code and versioned: its items, scoring, subtotals and
/// interpretation are those of the published instrument and are not editable (changing them would make the
/// scores incomparable with the literature and with earlier scores). Hospitals switch an instrument on or off;
/// a licensed instrument starts off.
/// </summary>
public sealed record OutcomeInstrument(
    string Code,
    int Version,
    string NameEn,
    string NameAr,
    string ShortName,
    OutcomeInstrumentKind Kind,
    decimal Min,
    decimal Max,
    bool HigherIsBetter,
    bool RequiresLicence,
    string InstructionsEn,
    string InstructionsAr,
    IReadOnlyList<OutcomeSection> Sections,
    IReadOnlyList<OutcomeSubscore> Subscores,
    IReadOnlyList<OutcomeBand> Bands,
    OutcomeTimedTest? Timed = null,
    OutcomeContextChoice? Context = null,
    string? Notice = null)
{
    public bool DefaultActive => !RequiresLicence;

    /// <summary>False for a profile instrument, which grades items separately and has no total, band or goal.</summary>
    public bool HasTotal => Kind != OutcomeInstrumentKind.Profile;

    public IEnumerable<OutcomeItem> Items() => Sections.SelectMany(s => s.Items);

    public OutcomeBand? BandFor(decimal result) =>
        Bands.FirstOrDefault(b => result >= b.From && (b.Below is null || result < b.Below));
}

/// <summary>One answer: the item's score (a timed trial's seconds) and, where the item asks for one, its mode.</summary>
public sealed record OutcomeResponse(string ItemCode, decimal Value, string? Mode = null);

/// <summary>The scored result; <see cref="Total"/> is null for a profile instrument, which has none.</summary>
public sealed record OutcomeResult(decimal? Total, IReadOnlyDictionary<string, decimal> Subscores, OutcomeBand? Band);

/// <summary>The instruments the EMR offers, and their scoring.</summary>
public static class OutcomeInstruments
{
    public const string Fim = "FIM";
    public const string Berg = "BERG";
    public const string Barthel = "BARTHEL";
    public const string Tug = "TUG";
    public const string Mmse = "MMSE";
    public const string Mas = "MAS";

    private static readonly OutcomeOption[] FimLevels =
    [
        new(7, "7 — Complete independence (timely, safely)", "7 — استقلال تام (في الوقت المناسب وبأمان)"),
        new(6, "6 — Modified independence (device)", "6 — استقلال معدَّل (بأداة مساعدة)"),
        new(5, "5 — Supervision or set-up", "5 — إشراف أو تجهيز"),
        new(4, "4 — Minimal assist (patient does 75%+)", "4 — مساعدة بسيطة (المريض ينجز 75% فأكثر)"),
        new(3, "3 — Moderate assist (patient does 50%+)", "3 — مساعدة متوسطة (المريض ينجز 50% فأكثر)"),
        new(2, "2 — Maximal assist (patient does 25%+)", "2 — مساعدة قصوى (المريض ينجز 25% فأكثر)"),
        new(1, "1 — Total assist (less than 25%) or not testable", "1 — مساعدة كاملة (أقل من 25%) أو لا يمكن اختباره"),
    ];

    private static readonly OutcomeOption[] BergLevels =
    [
        new(4, "4 — Independent", "4 — مستقل"),
        new(3, "3 — Minimal supervision", "3 — إشراف بسيط"),
        new(2, "2 — Moderate assistance needed", "2 — يحتاج مساعدة متوسطة"),
        new(1, "1 — Needs maximum assistance", "1 — يحتاج مساعدة قصوى"),
        new(0, "0 — Unable", "0 — غير قادر"),
    ];

    private static OutcomeItem FimItem(string code, string en, string ar, IReadOnlyList<OutcomeMode>? modes = null) =>
        new(code, en, ar, FimLevels, modes);

    private static OutcomeItem BergItem(int number, string en, string ar, string hintEn, string hintAr) =>
        new($"B{number:00}", $"{number}. {en}", $"{number}. {ar}", BergLevels, null, hintEn, hintAr);

    private static OutcomeItem BarthelItem(string code, string en, string ar, params OutcomeOption[] options) => new(code, en, ar, options);

    public static readonly OutcomeInstrument FimInstrument = new(
        Fim, 1, "Functional Independence Measure (FIM™)", "مقياس الاستقلال الوظيفي (FIM™)", "FIM", OutcomeInstrumentKind.Scored, 18, 126,
        HigherIsBetter: true, RequiresLicence: true,
        "Score every item; leave no blanks. Enter 1 if the patient is not testable due to risk.",
        "قيّم كل البنود ولا تترك أي بند فارغاً. أدخل 1 إذا تعذّر اختبار المريض لوجود خطر.",
        [
            new("SELF-CARE", "Self-care", "العناية الذاتية",
            [
                FimItem("A", "A. Eating", "أ. الأكل"),
                FimItem("B", "B. Grooming", "ب. العناية بالمظهر"),
                FimItem("C", "C. Bathing", "ج. الاستحمام"),
                FimItem("D", "D. Dressing — upper body", "د. ارتداء الملابس — الجزء العلوي"),
                FimItem("E", "E. Dressing — lower body", "هـ. ارتداء الملابس — الجزء السفلي"),
                FimItem("F", "F. Toileting", "و. استخدام المرحاض"),
            ]),
            new("SPHINCTER", "Sphincter control", "التحكم بالمصرّات",
            [
                FimItem("G", "G. Bladder management", "ز. التحكم بالمثانة"),
                FimItem("H", "H. Bowel management", "ح. التحكم بالأمعاء"),
            ]),
            new("TRANSFERS", "Transfers", "الانتقال",
            [
                FimItem("I", "I. Bed, chair, wheelchair", "ط. السرير والكرسي والكرسي المتحرك"),
                FimItem("J", "J. Toilet", "ي. المرحاض"),
                FimItem("K", "K. Tub, shower", "ك. حوض الاستحمام والدُّش"),
            ]),
            new("LOCOMOTION", "Locomotion", "التنقّل",
            [
                FimItem("L", "L. Walk / wheelchair", "ل. المشي / الكرسي المتحرك",
                [new("W", "Walk", "مشي"), new("C", "Wheelchair", "كرسي متحرك"), new("B", "Both", "كلاهما")]),
                FimItem("M", "M. Stairs", "م. الدرج"),
            ]),
            new("COMMUNICATION", "Communication", "التواصل",
            [
                FimItem("N", "N. Comprehension", "ن. الفهم",
                [new("A", "Auditory", "سمعي"), new("V", "Visual", "بصري"), new("B", "Both", "كلاهما")]),
                FimItem("O", "O. Expression", "س. التعبير",
                [new("V", "Vocal", "لفظي"), new("N", "Nonvocal", "غير لفظي"), new("B", "Both", "كلاهما")]),
            ]),
            new("SOCIAL-COGNITION", "Social cognition", "الإدراك الاجتماعي",
            [
                FimItem("P", "P. Social interaction", "ع. التفاعل الاجتماعي"),
                FimItem("Q", "Q. Problem solving", "ف. حل المشكلات"),
                FimItem("R", "R. Memory", "ص. الذاكرة"),
            ]),
        ],
        [
            new("MOTOR", "Motor subtotal", "المجموع الحركي", ["A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M"]),
            new("COGNITIVE", "Cognitive subtotal", "المجموع الإدراكي", ["N", "O", "P", "Q", "R"]),
        ],
        [],
        Notice: "FIM™ instrument. Copyright © 1997 Uniform Data System for Medical Rehabilitation, a division of UB Foundation Activities, Inc. "
            + "Use requires a licence from UDSMR.");

    public static readonly OutcomeInstrument BergInstrument = new(
        Berg, 1, "Berg Balance Scale (BBS)", "مقياس بيرغ للتوازن (BBS)", "Berg", OutcomeInstrumentKind.Scored, 0, 56,
        HigherIsBetter: true, RequiresLicence: false,
        "14 functional tasks, each scored 0–4. Lower scores indicate a higher risk of falling.",
        "14 مهمة وظيفية، تُقيَّم كل منها من 0 إلى 4. كلما انخفضت الدرجة زاد خطر السقوط.",
        [
            new("SITTING", "Sitting balance", "التوازن جلوساً",
            [
                BergItem(1, "Sitting to standing", "من الجلوس إلى الوقوف", "Rise from a chair without using hands", "النهوض من الكرسي دون استخدام اليدين"),
                BergItem(2, "Sitting unsupported", "الجلوس دون سند", "Sit unsupported for 2 minutes", "الجلوس دون سند لمدة دقيقتين"),
            ]),
            new("STANDING", "Standing balance", "التوازن وقوفاً",
            [
                BergItem(3, "Standing unsupported", "الوقوف دون سند", "Stand safely without support for 2 minutes", "الوقوف بأمان دون سند لمدة دقيقتين"),
                BergItem(4, "Standing with eyes closed", "الوقوف مع إغلاق العينين", "Stand with eyes closed for 10 seconds", "الوقوف مغمض العينين لمدة 10 ثوانٍ"),
                BergItem(5, "Standing with feet together", "الوقوف والقدمان متلاصقتان", "Stand with feet together for 1 minute", "الوقوف والقدمان متلاصقتان لمدة دقيقة"),
                BergItem(6, "Standing on one foot", "الوقوف على قدم واحدة", "Lift one foot and hold for 10 seconds", "رفع قدم واحدة والثبات 10 ثوانٍ"),
                BergItem(7, "Turning to look behind", "الالتفات للنظر إلى الخلف", "Turn and look behind over both shoulders", "الالتفات والنظر للخلف فوق الكتفين"),
                BergItem(8, "Retrieving object from floor", "التقاط غرض عن الأرض", "Pick up an object from the floor safely", "التقاط غرض عن الأرض بأمان"),
                BergItem(9, "Tandem standing", "الوقوف بقدم أمام الأخرى", "One foot directly in front of the other, hold 30 seconds", "قدم أمام الأخرى مباشرة والثبات 30 ثانية"),
            ]),
            new("DYNAMIC", "Dynamic balance", "التوازن الحركي",
            [
                BergItem(10, "Reaching forward with outstretched arm", "مدّ الذراع إلى الأمام", "Reach forward as far as possible", "مدّ الذراع للأمام أبعد ما يمكن"),
                BergItem(11, "Standing to sitting", "من الوقوف إلى الجلوس", "Sit down from a standing position", "الجلوس من وضعية الوقوف"),
                BergItem(12, "Transfer", "الانتقال", "Move safely between chairs (with and without armrests)", "الانتقال بأمان بين كرسيين (بمسند ذراعين وبدونه)"),
                BergItem(13, "Turning 360 degrees", "الدوران 360 درجة", "Turn a full circle in both directions", "الدوران دورة كاملة في الاتجاهين"),
                BergItem(14, "Stool stepping", "وضع القدم على درجة", "Place each foot alternately on a stool 4 times", "وضع كل قدم بالتناوب على درجة 4 مرات"),
            ]),
        ],
        [],
        [
            new("HIGH-FALL-RISK", 0, 21, "0–20", "High fall risk", "خطر سقوط مرتفع", OutcomeBandTone.Danger),
            new("MEDIUM-FALL-RISK", 21, 41, "21–40", "Medium fall risk", "خطر سقوط متوسط", OutcomeBandTone.Caution),
            new("LOW-FALL-RISK", 41, null, "41–56", "Low fall risk", "خطر سقوط منخفض", OutcomeBandTone.Good),
        ]);

    public static readonly OutcomeInstrument BarthelInstrument = new(
        Barthel, 1, "Barthel Index", "مؤشر بارثل", "Barthel", OutcomeInstrumentKind.Scored, 0, 100,
        HigherIsBetter: true, RequiresLicence: false,
        "Ten activities of daily living. Most studies use 60/61 (moderate dependency) as the cut-off.",
        "عشرة أنشطة من الحياة اليومية. تعتمد معظم الدراسات الدرجة 60/61 (اعتماد متوسط) حدّاً فاصلاً.",
        [
            new("ADL", "Activities of daily living", "أنشطة الحياة اليومية",
            [
                BarthelItem("FEEDING", "Feeding", "الأكل",
                    new(0, "0 — Unable", "0 — غير قادر"),
                    new(5, "5 — Needs help cutting, spreading butter, etc., or requires a modified diet", "5 — يحتاج مساعدة في التقطيع ودهن الزبدة ونحوها، أو يحتاج حمية معدّلة"),
                    new(10, "10 — Independent", "10 — مستقل")),
                BarthelItem("BATHING", "Bathing", "الاستحمام",
                    new(0, "0 — Dependent", "0 — معتمد على غيره"),
                    new(5, "5 — Independent (or in shower)", "5 — مستقل (أو تحت الدُّش)")),
                BarthelItem("GROOMING", "Grooming", "العناية بالمظهر",
                    new(0, "0 — Needs help with personal care", "0 — يحتاج مساعدة في العناية الشخصية"),
                    new(5, "5 — Independent face/hair/teeth/shaving (implements provided)", "5 — مستقل في الوجه والشعر والأسنان والحلاقة (مع توفير الأدوات)")),
                BarthelItem("DRESSING", "Dressing", "ارتداء الملابس",
                    new(0, "0 — Dependent", "0 — معتمد على غيره"),
                    new(5, "5 — Needs help but can do about half unaided", "5 — يحتاج مساعدة لكنه ينجز نحو النصف وحده"),
                    new(10, "10 — Independent (including buttons, zips, laces, etc.)", "10 — مستقل (بما فيها الأزرار والسحّابات والأربطة)")),
                BarthelItem("BOWELS", "Bowels", "الأمعاء",
                    new(0, "0 — Incontinent (or needs to be given enemas)", "0 — سلس (أو يحتاج حقنة شرجية)"),
                    new(5, "5 — Occasional accident", "5 — حوادث عرضية"),
                    new(10, "10 — Continent", "10 — متحكّم")),
                BarthelItem("BLADDER", "Bladder", "المثانة",
                    new(0, "0 — Incontinent, or catheterized and unable to manage alone", "0 — سلس، أو بقسطرة ولا يستطيع التعامل معها وحده"),
                    new(5, "5 — Occasional accident", "5 — حوادث عرضية"),
                    new(10, "10 — Continent", "10 — متحكّم")),
                BarthelItem("TOILET", "Toilet use", "استخدام المرحاض",
                    new(0, "0 — Dependent", "0 — معتمد على غيره"),
                    new(5, "5 — Needs some help, but can do something alone", "5 — يحتاج بعض المساعدة لكنه ينجز جزءاً وحده"),
                    new(10, "10 — Independent (on and off, dressing, wiping)", "10 — مستقل (الجلوس والقيام واللباس والتنظيف)")),
                BarthelItem("TRANSFERS", "Transfers (bed to chair and back)", "الانتقال (من السرير إلى الكرسي والعكس)",
                    new(0, "0 — Unable, no sitting balance", "0 — غير قادر، لا توازن في الجلوس"),
                    new(5, "5 — Major help (one or two people, physical), can sit", "5 — مساعدة كبيرة (شخص أو شخصان، جسدية)، يستطيع الجلوس"),
                    new(10, "10 — Minor help (verbal or physical)", "10 — مساعدة بسيطة (لفظية أو جسدية)"),
                    new(15, "15 — Independent", "15 — مستقل")),
                BarthelItem("MOBILITY", "Mobility (on level surfaces)", "الحركة (على سطح مستوٍ)",
                    new(0, "0 — Immobile or < 50 yards", "0 — لا يتحرك أو أقل من 50 ياردة"),
                    new(5, "5 — Wheelchair independent, including corners, > 50 yards", "5 — مستقل بالكرسي المتحرك بما فيها الزوايا، أكثر من 50 ياردة"),
                    new(10, "10 — Walks with help of one person (verbal or physical) > 50 yards", "10 — يمشي بمساعدة شخص واحد (لفظية أو جسدية) أكثر من 50 ياردة"),
                    new(15, "15 — Independent (may use any aid, e.g. stick) > 50 yards", "15 — مستقل (قد يستخدم أداة مساعدة كالعكاز) أكثر من 50 ياردة")),
                BarthelItem("STAIRS", "Stairs", "الدرج",
                    new(0, "0 — Unable", "0 — غير قادر"),
                    new(5, "5 — Needs help (verbal, physical, carrying aid)", "5 — يحتاج مساعدة (لفظية أو جسدية أو حمل الأداة)"),
                    new(10, "10 — Independent", "10 — مستقل")),
            ]),
        ],
        [],
        [
            new("TOTAL-DEPENDENCY", 0, 21, "0–20", "Total dependency", "اعتماد كلّي", OutcomeBandTone.Danger),
            new("SEVERE-DEPENDENCY", 21, 61, "21–60", "Severe dependency", "اعتماد شديد", OutcomeBandTone.Danger),
            new("MODERATE-DEPENDENCY", 61, 91, "61–90", "Moderate dependency", "اعتماد متوسط", OutcomeBandTone.Caution),
            new("SLIGHT-DEPENDENCY", 91, 100, "91–99", "Slight dependency", "اعتماد طفيف", OutcomeBandTone.Good),
            new("INDEPENDENT", 100, null, "100", "Independent", "مستقل", OutcomeBandTone.Good),
        ]);

    public static readonly OutcomeInstrument TugInstrument = new(
        Tug, 1, "Timed Up and Go (TUG)", "اختبار القيام والمشي الموقوت (TUG)", "TUG", OutcomeInstrumentKind.Timed, 0, 600,
        HigherIsBetter: false, RequiresLicence: false,
        "From sitting: stand, walk 3 metres, turn, walk back and sit. Start the stopwatch on \"Go\" and stop it when the buttocks "
            + "touch the chair. Three trials; the result is the mean in seconds.",
        "من الجلوس: الوقوف، المشي 3 أمتار، الالتفاف، العودة والجلوس. ابدأ الساعة عند قول \"انطلق\" وأوقفها عند ملامسة المقعد. "
            + "ثلاث محاولات، والنتيجة متوسطها بالثواني.",
        [
            new("TRIALS", "Trials", "المحاولات",
            [
                new("T1", "Trial 1 (seconds)", "المحاولة 1 (ثانية)", []),
                new("T2", "Trial 2 (seconds)", "المحاولة 2 (ثانية)", []),
                new("T3", "Trial 3 (seconds)", "المحاولة 3 (ثانية)", []),
            ]),
        ],
        [],
        [
            new("NORMAL", 0, 12, "< 12 s", "Within normal limits", "ضمن الحدود الطبيعية", OutcomeBandTone.Good),
            new("FALL-RISK", 12, null, "≥ 12 s", "Increased fall risk — assess further", "خطر سقوط مرتفع — يحتاج تقييماً إضافياً", OutcomeBandTone.Danger),
        ],
        Timed: new OutcomeTimedTest(3, 600),
        Context: new OutcomeContextChoice("Walking aid used", "أداة المشي المستخدمة",
        [
            new("NONE", "None", "بدون"),
            new("STICK", "Stick / cane", "عكاز يدوي"),
            new("CRUTCHES", "Crutches", "عكازات إبطية"),
            new("WALKER", "Walker / frame", "مشّاية"),
            new("OTHER", "Other device", "أداة أخرى"),
        ]));

    /// <summary>"n — n correct" down to 0, for an MMSE task worth <paramref name="max"/> points (one per correct answer).</summary>
    private static OutcomeOption[] MmsePoints(int max) =>
        max == 1
            ? [new(1, "1 — Correct", "1 — صحيح"), new(0, "0 — Incorrect", "0 — خطأ")]
            :
            [
                .. Enumerable.Range(0, max + 1).Reverse().Select(n => n == 0
                    ? new OutcomeOption(0, "0 — None correct", "0 — لا إجابة صحيحة")
                    : new OutcomeOption(n, $"{n} — {n} of {max} correct", $"{n} — {n} من {max} صحيحة")),
            ];

    private static OutcomeItem MmseItem(string code, string en, string ar, int max, string hintEn, string hintAr) =>
        new(code, en, ar, MmsePoints(max), null, hintEn, hintAr);

    public static readonly OutcomeInstrument MmseInstrument = new(
        Mmse, 1, "Mini-Mental State Examination (MMSE)", "الفحص المصغّر للحالة العقلية (MMSE)", "MMSE", OutcomeInstrumentKind.Scored, 0, 30,
        HigherIsBetter: true, RequiresLicence: true,
        "A cognitive screening test. Score every task; one point for each correct answer.",
        "اختبار فحص للقدرات الإدراكية. قيّم كل المهام؛ نقطة لكل إجابة صحيحة.",
        [
            new("ORIENTATION", "Orientation", "التوجّه",
            [
                MmseItem("ORIENT-TIME", "Orientation to time", "التوجّه في الزمان", 5,
                    "Year, month, day, date, season — one point each", "السنة، الشهر، اليوم، التاريخ، الفصل — نقطة لكلٍّ منها"),
                MmseItem("ORIENT-PLACE", "Orientation to place", "التوجّه في المكان", 5,
                    "Country, governorate, town, hospital, ward (clinic) — one point each", "الدولة، المحافظة، المدينة، المستشفى، القسم (العيادة) — نقطة لكلٍّ منها"),
            ]),
            new("REGISTRATION", "Registration", "التسجيل",
            [
                MmseItem("REGISTRATION", "Registration", "التسجيل", 3,
                    "Name three objects (e.g. apple, pen, table); the patient repeats them — one point each",
                    "سمِّ ثلاثة أشياء (مثل تفاحة، قلم، طاولة) ويكرّرها المريض — نقطة لكلٍّ منها"),
            ]),
            new("ATTENTION", "Attention", "الانتباه",
            [
                MmseItem("ATTENTION", "Attention and calculation", "الانتباه والحساب", 5,
                    "Subtract 7 from 100 five times (93, 86, 79, 72, 65); or spell WORLD backwards (D L R O W). Score the better task",
                    "اطرح 7 من 100 خمس مرات (93، 86، 79، 72، 65)؛ أو تهجئة WORLD بالعكس (D L R O W). احتسب الأفضل منهما"),
            ]),
            new("RECALL", "Recall", "الاسترجاع",
            [
                MmseItem("RECALL", "Recall", "الاسترجاع", 3,
                    "Ask for the three objects learned earlier — one point each", "اسأل عن الأشياء الثلاثة التي حُفظت سابقاً — نقطة لكلٍّ منها"),
            ]),
            new("LANGUAGE", "Language", "اللغة",
            [
                MmseItem("NAMING", "Naming", "التسمية", 2, "Name a pencil and a watch", "تسمية قلم رصاص وساعة"),
                MmseItem("REPETITION", "Repetition", "التكرار", 1, "Repeat: \"No ifs, ands or buts\"", "تكرار عبارة: \"لا إذا ولا لكن ولا أو\""),
                MmseItem("COMMAND", "Three-stage command", "أمر من ثلاث مراحل", 3,
                    "\"Take this paper in your right hand, fold it in half and place it on the table\" — one point per stage",
                    "\"خذ هذه الورقة بيدك اليمنى، اطوِها نصفين وضعها على الطاولة\" — نقطة لكل مرحلة"),
                MmseItem("READING", "Reading", "القراءة", 1, "Read and obey a written command: \"Close your eyes\"", "قراءة أمر مكتوب وتنفيذه: \"أغمض عينيك\""),
                MmseItem("WRITING", "Writing", "الكتابة", 1, "Write a sentence; correct if it has a subject and a verb", "كتابة جملة؛ صحيحة إن احتوت فاعلاً وفعلاً"),
            ]),
            new("COPYING", "Copying", "النسخ",
            [
                MmseItem("COPYING", "Copying", "النسخ", 1,
                    "Copy intersecting pentagons; correct if they overlap and each has five sides",
                    "نسخ خماسيين متقاطعين؛ صحيح إن تداخلا وكان لكلٍّ منهما خمسة أضلاع"),
            ]),
        ],
        [],
        [
            new("SEVERE-COGNITIVE", 0, 10, "≤ 9", "Severe cognitive impairment", "ضعف إدراكي شديد", OutcomeBandTone.Danger),
            new("MODERATE-COGNITIVE", 10, 18, "10–17", "Moderate cognitive impairment", "ضعف إدراكي متوسط", OutcomeBandTone.Danger),
            new("MILD-COGNITIVE", 18, 24, "18–23", "Mild cognitive impairment", "ضعف إدراكي بسيط", OutcomeBandTone.Caution),
            new("NORMAL-COGNITION", 24, null, "24–30", "Normal cognition", "إدراك طبيعي", OutcomeBandTone.Good),
        ],
        Notice: "Mini-Mental State Examination. Copyright © 1975, 1998, 2001 by Mini Mental, LLC. Published by Psychological Assessment "
            + "Resources, Inc. (PAR). Use requires a licence from PAR.");

    private static readonly OutcomeOption[] AshworthGrades =
    [
        new(0, "0 — No increase in muscle tone", "0 — لا زيادة في التوتر العضلي"),
        new(1, "1 — Slight increase in tone: a catch and release, or minimal resistance at the end of the range",
            "1 — زيادة طفيفة في التوتر: التقاط ثم إفلات، أو مقاومة بسيطة في نهاية المدى الحركي"),
        new(1.5m, "1+ — Slight increase in tone: a catch followed by minimal resistance through less than half of the range",
            "1+ — زيادة طفيفة في التوتر: التقاط تتبعه مقاومة بسيطة خلال أقل من نصف المدى الحركي", Display: "1+"),
        new(2, "2 — More marked increase in tone through most of the range, but the part is easily moved",
            "2 — زيادة أوضح في التوتر خلال معظم المدى الحركي، لكن الطرف يتحرك بسهولة"),
        new(3, "3 — Considerable increase in tone; passive movement is difficult", "3 — زيادة كبيرة في التوتر، والحركة السلبية صعبة"),
        new(4, "4 — Affected part is rigid in flexion or extension", "4 — الجزء المصاب متيبّس في الثني أو البسط"),
    ];

    /// <summary>One muscle group, graded on each side separately.</summary>
    private static OutcomeSection AshworthMuscle(string code, string en, string ar) =>
        new(code, en, ar,
        [
            new($"{code}-R", $"{en} — right", $"{ar} — يمين", AshworthGrades),
            new($"{code}-L", $"{en} — left", $"{ar} — يسار", AshworthGrades),
        ]);

    public static readonly OutcomeInstrument MasInstrument = new(
        Mas, 1, "Modified Ashworth Scale (spasticity)", "مقياس أشوورث المعدَّل (التشنّج)", "MAS", OutcomeInstrumentKind.Profile, 0, 4,
        HigherIsBetter: false, RequiresLicence: false,
        "Move the limb passively through its full range and grade the resistance. Grade only the muscle groups examined; "
            + "leave the rest ungraded. Each muscle group is compared with its own earlier grade.",
        "حرّك الطرف حركة سلبية خلال مداه الكامل وقيّم المقاومة. قيّم المجموعات العضلية التي فحصتها فقط واترك الباقي دون تقييم. "
            + "تُقارن كل مجموعة عضلية بتقييمها السابق.",
        [
            AshworthMuscle("ELBOW-FLEX", "Elbow flexors", "ثنيات المرفق"),
            AshworthMuscle("WRIST-FLEX", "Wrist flexors", "ثنيات الرسغ"),
            AshworthMuscle("FINGER-FLEX", "Finger flexors", "ثنيات الأصابع"),
            AshworthMuscle("HIP-ADD", "Hip adductors", "مقرّبات الورك"),
            AshworthMuscle("KNEE-EXT", "Knee extensors", "باسطات الركبة"),
            AshworthMuscle("KNEE-FLEX", "Knee flexors", "ثنيات الركبة"),
            AshworthMuscle("ANKLE-PF", "Ankle plantar flexors", "الثنيات الأخمصية للكاحل"),
        ],
        [],
        []);

    public static IReadOnlyList<OutcomeInstrument> All { get; } =
        [FimInstrument, BergInstrument, BarthelInstrument, TugInstrument, MmseInstrument, MasInstrument];

    public static OutcomeInstrument? Find(string code) => All.FirstOrDefault(i => string.Equals(i.Code, code, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Validates a complete set of answers against the instrument and scores it. A scored instrument needs every
    /// item answered with one of its options (and a mode where the item asks for one); a timed test needs at least
    /// one trial within range; a profile needs at least one item graded, and has no total.
    /// </summary>
    public static OutcomeResult Score(OutcomeInstrument instrument, IReadOnlyCollection<OutcomeResponse> responses, string? context)
    {
        var byItem = new Dictionary<string, OutcomeResponse>(StringComparer.Ordinal);
        foreach (var response in responses)
        {
            if (instrument.Items().All(i => i.Code != response.ItemCode))
                throw new ArgumentException($"'{response.ItemCode}' is not an item of {instrument.ShortName}.", nameof(responses));

            if (!byItem.TryAdd(response.ItemCode, response))
                throw new ArgumentException($"{instrument.ShortName} item '{response.ItemCode}' is answered twice.", nameof(responses));
        }

        if (instrument.Context is { } choice && choice.Options.All(o => o.Code != context))
            throw new ArgumentException($"{choice.LabelEn} is required for {instrument.ShortName}.", nameof(context));

        if (instrument.Context is null && context is not null)
            throw new ArgumentException($"{instrument.ShortName} records no context choice.", nameof(context));

        return instrument.Kind switch
        {
            OutcomeInstrumentKind.Timed => ScoreTimed(instrument, byItem),
            OutcomeInstrumentKind.Profile => ScoreProfile(instrument, byItem),
            _ => ScoreItems(instrument, byItem),
        };
    }

    private static OutcomeResult ScoreProfile(OutcomeInstrument instrument, Dictionary<string, OutcomeResponse> byItem)
    {
        if (byItem.Count == 0)
            throw new ArgumentException($"{instrument.ShortName}: grade at least one item.", nameof(byItem));

        foreach (var item in instrument.Items())
        {
            if (!byItem.TryGetValue(item.Code, out var response))
                continue;

            if (item.Options.All(o => o.Value != response.Value))
                throw new ArgumentException($"{instrument.ShortName}: {response.Value} is not a grade of '{item.NameEn}'.", nameof(byItem));

            if (response.Mode is not null)
                throw new ArgumentException($"{instrument.ShortName}: '{item.NameEn}' has no mode.", nameof(byItem));
        }

        return new OutcomeResult(null, new Dictionary<string, decimal>(), null);
    }

    private static OutcomeResult ScoreItems(OutcomeInstrument instrument, Dictionary<string, OutcomeResponse> byItem)
    {
        foreach (var item in instrument.Items())
        {
            if (!byItem.TryGetValue(item.Code, out var response))
                throw new ArgumentException($"{instrument.ShortName}: '{item.NameEn}' is not scored. Every item must be scored.", nameof(byItem));

            if (item.Options.All(o => o.Value != response.Value))
                throw new ArgumentException($"{instrument.ShortName}: {response.Value} is not a score of '{item.NameEn}'.", nameof(byItem));

            if (item.Modes is { Count: > 0 } modes)
            {
                if (modes.All(m => m.Code != response.Mode))
                    throw new ArgumentException($"{instrument.ShortName}: '{item.NameEn}' needs its mode.", nameof(byItem));
            }
            else if (response.Mode is not null)
            {
                throw new ArgumentException($"{instrument.ShortName}: '{item.NameEn}' has no mode.", nameof(byItem));
            }
        }

        var total = byItem.Values.Sum(r => r.Value);
        var subscores = instrument.Subscores.ToDictionary(s => s.Code, s => s.ItemCodes.Sum(code => byItem[code].Value));
        return new OutcomeResult(total, subscores, instrument.BandFor(total));
    }

    private static OutcomeResult ScoreTimed(OutcomeInstrument instrument, Dictionary<string, OutcomeResponse> byItem)
    {
        var timed = instrument.Timed!;

        if (byItem.Count == 0)
            throw new ArgumentException($"{instrument.ShortName}: record at least one trial.", nameof(byItem));

        foreach (var response in byItem.Values)
        {
            if (response.Value <= 0 || response.Value > timed.MaxSeconds)
                throw new ArgumentException($"{instrument.ShortName}: a trial takes more than 0 and at most {timed.MaxSeconds} seconds.", nameof(byItem));

            if (response.Mode is not null)
                throw new ArgumentException($"{instrument.ShortName}: a trial has no mode.", nameof(byItem));
        }

        var mean = Math.Round(byItem.Values.Average(r => r.Value), 1, MidpointRounding.AwayFromZero);
        return new OutcomeResult(mean, new Dictionary<string, decimal>(), instrument.BandFor(mean));
    }
}
