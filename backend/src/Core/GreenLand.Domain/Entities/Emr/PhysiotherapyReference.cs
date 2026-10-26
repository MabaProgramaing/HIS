namespace GreenLand.Domain.Entities.Emr;

/// <summary>A movement measured with a goniometer, with its normal range in degrees (AAOS).</summary>
public sealed record RomMovement(string Code, string NameEn, string NameAr, int NormalDegrees, bool Bilateral = true);

public sealed record MmtMuscle(string Code, string NameEn, string NameAr, bool Bilateral = true);

public enum ReflexKind
{
    /// <summary>Graded 0 (absent) to 4 (clonus); 2 is normal.</summary>
    DeepTendon = 1,

    /// <summary>0 absent, 1 present (present is normal).</summary>
    Superficial = 2,

    /// <summary>0 negative, 1 positive (positive is abnormal).</summary>
    Pathological = 3,
}

public sealed record PhysioReflex(string Code, string NameEn, string NameAr, ReflexKind Kind);

public sealed record BodyRegion(string Code, string NameEn, string NameAr);

/// <summary>
/// The fixed physiotherapy reference lists: standardized measurements whose normal values come from the
/// literature (ranges of motion, Oxford-graded muscle groups, reflexes) and the anatomical regions a pain site
/// on the body chart falls in. Hospital-specific lists -- pain character, aggravating and easing factors,
/// special tests, interventions, home exercises -- are reference catalogs the administrator manages instead.
/// </summary>
public static class PhysiotherapyReference
{
    public static IReadOnlyList<RomMovement> RomMovements { get; } =
    [
        new("CERVICAL-FLEX", "Cervical flexion", "ثني الرقبة", 45, Bilateral: false),
        new("CERVICAL-EXT", "Cervical extension", "بسط الرقبة", 45, Bilateral: false),
        new("CERVICAL-LATFLEX", "Cervical lateral flexion", "الانثناء الجانبي للرقبة", 45),
        new("CERVICAL-ROT", "Cervical rotation", "دوران الرقبة", 80),
        new("SHOULDER-FLEX", "Shoulder flexion", "ثني الكتف", 180),
        new("SHOULDER-EXT", "Shoulder extension", "بسط الكتف", 60),
        new("SHOULDER-ABD", "Shoulder abduction", "تبعيد الكتف", 180),
        new("SHOULDER-ER", "Shoulder external rotation", "الدوران الخارجي للكتف", 90),
        new("SHOULDER-IR", "Shoulder internal rotation", "الدوران الداخلي للكتف", 70),
        new("ELBOW-FLEX", "Elbow flexion", "ثني المرفق", 150),
        new("FOREARM-SUP", "Forearm supination", "استلقاء الساعد", 80),
        new("FOREARM-PRO", "Forearm pronation", "كبّ الساعد", 80),
        new("WRIST-FLEX", "Wrist flexion", "ثني الرسغ", 80),
        new("WRIST-EXT", "Wrist extension", "بسط الرسغ", 70),
        new("LUMBAR-FLEX", "Lumbar flexion", "ثني أسفل الظهر", 80, Bilateral: false),
        new("LUMBAR-EXT", "Lumbar extension", "بسط أسفل الظهر", 25, Bilateral: false),
        new("LUMBAR-LATFLEX", "Lumbar lateral flexion", "الانثناء الجانبي لأسفل الظهر", 35),
        new("HIP-FLEX", "Hip flexion", "ثني الورك", 120),
        new("HIP-EXT", "Hip extension", "بسط الورك", 30),
        new("HIP-ABD", "Hip abduction", "تبعيد الورك", 45),
        new("HIP-ADD", "Hip adduction", "تقريب الورك", 30),
        new("HIP-ER", "Hip external rotation", "الدوران الخارجي للورك", 45),
        new("HIP-IR", "Hip internal rotation", "الدوران الداخلي للورك", 45),
        new("KNEE-FLEX", "Knee flexion", "ثني الركبة", 135),
        // Full extension is 0°; a knee that stops short is recorded negative (an extension lag of 10° is -10).
        new("KNEE-EXT", "Knee extension", "بسط الركبة", 0),
        new("ANKLE-DF", "Ankle dorsiflexion", "الثني الظهري للكاحل", 20),
        new("ANKLE-PF", "Ankle plantar flexion", "الثني الأخمصي للكاحل", 50),
        new("ANKLE-INV", "Ankle inversion", "قلب القدم للداخل", 35),
        new("ANKLE-EV", "Ankle eversion", "قلب القدم للخارج", 15),
    ];

    public static IReadOnlyList<MmtMuscle> MmtMuscles { get; } =
    [
        new("NECK-FLEX", "Neck flexors", "ثنيات الرقبة", Bilateral: false),
        new("NECK-EXT", "Neck extensors", "باسطات الرقبة", Bilateral: false),
        new("SHOULDER-FLEX", "Shoulder flexors", "ثنيات الكتف"),
        new("SHOULDER-ABD", "Shoulder abductors", "مبعدات الكتف"),
        new("SHOULDER-EXT", "Shoulder extensors", "باسطات الكتف"),
        new("SHOULDER-ER", "Shoulder external rotators", "الدوّارات الخارجية للكتف"),
        new("SHOULDER-IR", "Shoulder internal rotators", "الدوّارات الداخلية للكتف"),
        new("ELBOW-FLEX", "Elbow flexors", "ثنيات المرفق"),
        new("ELBOW-EXT", "Elbow extensors", "باسطات المرفق"),
        new("WRIST-FLEX", "Wrist flexors", "ثنيات الرسغ"),
        new("WRIST-EXT", "Wrist extensors", "باسطات الرسغ"),
        new("GRIP", "Grip", "قبضة اليد"),
        new("TRUNK-FLEX", "Trunk flexors", "ثنيات الجذع", Bilateral: false),
        new("TRUNK-EXT", "Trunk extensors", "باسطات الجذع", Bilateral: false),
        new("HIP-FLEX", "Hip flexors", "ثنيات الورك"),
        new("HIP-EXT", "Hip extensors", "باسطات الورك"),
        new("HIP-ABD", "Hip abductors", "مبعدات الورك"),
        new("HIP-ADD", "Hip adductors", "مقرّبات الورك"),
        new("KNEE-EXT", "Knee extensors (quadriceps)", "باسطات الركبة (الرباعية)"),
        new("KNEE-FLEX", "Knee flexors (hamstrings)", "ثنيات الركبة (أوتار المأبض)"),
        new("ANKLE-DF", "Ankle dorsiflexors", "الثنيات الظهرية للكاحل"),
        new("ANKLE-PF", "Ankle plantar flexors", "الثنيات الأخمصية للكاحل"),
    ];

    public static IReadOnlyList<PhysioReflex> Reflexes { get; } =
    [
        new("BICEPS", "Biceps", "ثنائية الرأس", ReflexKind.DeepTendon),
        new("TRICEPS", "Triceps", "ثلاثية الرأس", ReflexKind.DeepTendon),
        new("BRACHIORADIALIS", "Brachioradialis", "العضدية الكعبرية", ReflexKind.DeepTendon),
        new("PATELLAR", "Patellar", "الرضفي", ReflexKind.DeepTendon),
        new("ACHILLES", "Achilles", "أخيل", ReflexKind.DeepTendon),
        new("ABDOMINAL", "Abdominal", "البطني", ReflexKind.Superficial),
        new("PLANTAR", "Plantar", "الأخمصي", ReflexKind.Superficial),
        new("CREMASTERIC", "Cremasteric", "المشمّري", ReflexKind.Superficial),
        new("BABINSKI", "Babinski", "بابنسكي", ReflexKind.Pathological),
        new("HOFFMANN", "Hoffmann", "هوفمان", ReflexKind.Pathological),
        new("CLONUS", "Ankle clonus", "رمع الكاحل", ReflexKind.Pathological),
    ];

    /// <summary>The regions a pain site falls in, per side where the body has two; the chart names each circle by one.</summary>
    public static IReadOnlyList<BodyRegion> BodyRegions { get; } =
    [
        new("HEAD", "Head and face", "الرأس والوجه"),
        new("OCCIPUT", "Back of the head", "مؤخرة الرأس"),
        new("NECK", "Neck", "الرقبة"),
        new("CHEST", "Chest", "الصدر"),
        new("ABDOMEN", "Abdomen", "البطن"),
        new("UPPER-BACK", "Upper back", "أعلى الظهر"),
        new("LOWER-BACK", "Lower back", "أسفل الظهر"),
        .. Sided("SHOULDER", "shoulder", "الكتف"),
        .. Sided("UPPER-ARM", "upper arm", "العضد"),
        .. Sided("FOREARM", "forearm", "الساعد"),
        .. Sided("HAND", "hand", "اليد"),
        .. Sided("FLANK", "flank", "الخاصرة"),
        .. Sided("HIP", "hip", "الورك"),
        .. Sided("BUTTOCK", "buttock", "الألية"),
        .. Sided("THIGH", "thigh", "الفخذ"),
        .. Sided("KNEE", "knee", "الركبة"),
        .. Sided("POPLITEAL", "back of the knee", "خلف الركبة"),
        .. Sided("LEG", "shin", "الساق"),
        .. Sided("CALF", "calf", "ربلة الساق"),
        .. Sided("FOOT", "foot and ankle", "القدم والكاحل"),
        .. Sided("HEEL", "heel", "الكعب"),
    ];

    private static BodyRegion[] Sided(string code, string en, string ar) =>
    [
        new($"{code}-R", $"Right {en}", $"{ar} — يمين"),
        new($"{code}-L", $"Left {en}", $"{ar} — يسار"),
    ];

    public static RomMovement? FindMovement(string code) => RomMovements.FirstOrDefault(m => m.Code == code);

    public static MmtMuscle? FindMuscle(string code) => MmtMuscles.FirstOrDefault(m => m.Code == code);

    public static PhysioReflex? FindReflex(string code) => Reflexes.FirstOrDefault(r => r.Code == code);

    public static bool IsRegion(string code) => BodyRegions.Any(r => r.Code == code);

    /// <summary>The reference catalogs the assessment's coded lists come from (managed in Reference Data).</summary>
    public static class Catalogs
    {
        public const string PainCharacter = "pain-character";
        public const string PainAggravating = "pain-aggravating-factor";
        public const string PainEasing = "pain-easing-factor";
        public const string PainAssociatedSymptom = "pain-associated-symptom";
        public const string PostureFinding = "posture-finding";
        public const string SkinFinding = "skin-finding";
        public const string SpecialTest = "special-test";
        public const string Intervention = "physio-intervention";
        public const string HomeExercise = "home-exercise";
        public const string Occupation = "occupation";
    }
}
