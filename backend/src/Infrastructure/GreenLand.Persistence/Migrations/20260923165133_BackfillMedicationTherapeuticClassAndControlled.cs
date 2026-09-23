using Microsoft.EntityFrameworkCore.Migrations;

namespace GreenLand.Persistence.Migrations
{
    /// <summary>
    /// Data-only migration: corrects the therapeutic class, controlled flag and RxNorm code on the
    /// 35 starter-formulary medications that were already in the database before
    /// <c>ClinicalReferenceSeeder.SeedMedicationsAsync</c> was fixed. That seeder is idempotent by
    /// design ("existing codes are never overwritten") so the fix alone never touches a row that was
    /// already seeded -- it only helps a fresh database. This corrects the ones already out there.
    ///
    /// Each UPDATE is guarded on <c>"TherapeuticClassItemId" IS NULL</c>: every one of the 35 rows
    /// left that column null under the original defective seed, so the guard both targets exactly
    /// the rows still carrying the bug and, just as importantly, never overwrites a class a hospital
    /// admin may since have set by hand on the Reference Data screen.
    ///
    /// Safe to run before the catalog and formulary are seeded (a fresh database): the subquery and
    /// the WHERE clause both then match nothing, so this is a no-op there, and the normal seeder
    /// inserts the medications correctly from scratch afterwards.
    /// </summary>
    public partial class BackfillMedicationTherapeuticClassAndControlled : Migration
    {
        private const string ClassLookup = """
            (SELECT ci."Id" FROM emr."ClinicalCatalogItems" ci
             JOIN emr."ClinicalCatalogs" cc ON ci."CatalogId" = cc."Id"
             WHERE cc."Code" = 'therapeutic-class' AND ci."Code" = '{0}')
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // (medicationCode, therapeuticClassCode, therapeuticClassLabel, isControlled, rxNormCode)
            var rows = new (string Code, string ClassCode, string ClassLabel, bool Controlled, string? RxNorm)[]
            {
                ("MED-AMOX500", "ANTIBIOTIC-PENICILLIN", "Penicillins", false, "723"),
                ("MED-AUGM1G", "ANTIBIOTIC-PENICILLIN", "Penicillins", false, "19711"),
                ("MED-AZITH500", "ANTIBIOTIC-MACROLIDE", "Macrolides", false, "18631"),
                ("MED-CEFTRI1G", "ANTIBIOTIC-CEPHALOSPORIN", "Cephalosporins", false, "2193"),
                ("MED-CIPRO500", "ANTIBIOTIC-QUINOLONE", "Quinolones", false, "2551"),
                ("MED-METRO500", "ANTIBIOTIC-NITROIMIDAZOLE", "Nitroimidazoles", false, "6922"),
                ("MED-PARA500", "ANALGESIC-PARACETAMOL", "Paracetamol", false, "161"),
                ("MED-PARA1GIV", "ANALGESIC-PARACETAMOL", "Paracetamol", false, "161"),
                ("MED-IBU400", "ANALGESIC-NSAID", "NSAIDs", false, "5640"),
                ("MED-DICLO75", "ANALGESIC-NSAID", "NSAIDs", false, "3355"),
                ("MED-TRAMADOL50", "ANALGESIC-OPIOID", "Opioids", true, "10689"),
                ("MED-MORPH10", "ANALGESIC-OPIOID", "Opioids", true, "7052"),
                ("MED-OMEP20", "PPI", "Proton pump inhibitors", false, "7646"),
                ("MED-METF500", "ANTIDIABETIC-ORAL", "Oral antidiabetics", false, "6809"),
                ("MED-GLICLA80", "ANTIDIABETIC-ORAL", "Oral antidiabetics", false, "4816"),
                ("MED-INS-R", "ANTIDIABETIC-INSULIN", "Insulins", false, "253182"),
                ("MED-INS-GLAR", "ANTIDIABETIC-INSULIN", "Insulins", false, "274783"),
                ("MED-AMLO5", "ANTIHYPERTENSIVE-CCB", "Calcium channel blockers", false, "17767"),
                ("MED-LISIN10", "ANTIHYPERTENSIVE-ACEI", "ACE inhibitors", false, "29046"),
                ("MED-LOSAR50", "ANTIHYPERTENSIVE-ARB", "Angiotensin receptor blockers", false, "52175"),
                ("MED-BISOP5", "ANTIHYPERTENSIVE-BETABLOCKER", "Beta blockers", false, "19484"),
                ("MED-ATOR20", "STATIN", "Statins", false, "83367"),
                ("MED-ASA100", "ANTIPLATELET", "Antiplatelets", false, "1191"),
                ("MED-CLOPI75", "ANTIPLATELET", "Antiplatelets", false, "32968"),
                ("MED-WARF5", "ANTICOAGULANT", "Anticoagulants", false, "11289"),
                ("MED-ENOX40", "ANTICOAGULANT-LMWH", "Low molecular weight heparins", false, "67108"),
                ("MED-SALBU", "BRONCHODILATOR", "Bronchodilators", false, "435"),
                ("MED-BUDES", "CORTICOSTEROID", "Corticosteroids", false, "19831"),
                ("MED-PREDN5", "CORTICOSTEROID", "Corticosteroids", false, "8638"),
                ("MED-HYDROCORT100", "CORTICOSTEROID", "Corticosteroids", false, "5492"),
                ("MED-ONDAN4", "ANTIEMETIC", "Antiemetics", false, "26225"),
                ("MED-NS09", "IV-FLUID", "Intravenous fluids", false, "9863"),
                ("MED-RL", "IV-FLUID", "Intravenous fluids", false, null),
                ("MED-D5W", "IV-FLUID", "Intravenous fluids", false, "4850"),
                ("MED-KCL", "ELECTROLYTE", "Electrolyte concentrates", false, "8591"),
            };

            foreach (var (code, classCode, classLabel, controlled, rxNorm) in rows)
            {
                var classSubquery = string.Format(ClassLookup, classCode);
                var rxNormSql = rxNorm is null
                    ? "\"StandardCode\", \"CodingSystem\""
                    : $"'{rxNorm}', 'http://www.nlm.nih.gov/research/umls/rxnorm'";

                migrationBuilder.Sql($"""
                    UPDATE emr."MedicationDefinitions" SET
                        "TherapeuticClassItemId" = {classSubquery},
                        "TherapeuticClass" = '{classLabel}',
                        "IsControlled" = {(controlled ? "true" : "false")},
                        "StandardCode" = {(rxNorm is null ? "\"StandardCode\"" : $"'{rxNorm}'")},
                        "CodingSystem" = {(rxNorm is null ? "\"CodingSystem\"" : "'http://www.nlm.nih.gov/research/umls/rxnorm'")}
                    WHERE "Code" = '{code}' AND "TherapeuticClassItemId" IS NULL;
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            var codes = new[]
            {
                "MED-AMOX500", "MED-AUGM1G", "MED-AZITH500", "MED-CEFTRI1G", "MED-CIPRO500", "MED-METRO500",
                "MED-PARA500", "MED-PARA1GIV", "MED-IBU400", "MED-DICLO75", "MED-TRAMADOL50", "MED-MORPH10",
                "MED-OMEP20", "MED-METF500", "MED-GLICLA80", "MED-INS-R", "MED-INS-GLAR", "MED-AMLO5",
                "MED-LISIN10", "MED-LOSAR50", "MED-BISOP5", "MED-ATOR20", "MED-ASA100", "MED-CLOPI75",
                "MED-WARF5", "MED-ENOX40", "MED-SALBU", "MED-BUDES", "MED-PREDN5", "MED-HYDROCORT100",
                "MED-ONDAN4", "MED-NS09", "MED-RL", "MED-D5W", "MED-KCL",
            };

            var inList = string.Join(", ", Array.ConvertAll(codes, c => $"'{c}'"));

            migrationBuilder.Sql($"""
                UPDATE emr."MedicationDefinitions" SET
                    "TherapeuticClassItemId" = NULL,
                    "TherapeuticClass" = NULL,
                    "IsControlled" = false,
                    "StandardCode" = NULL,
                    "CodingSystem" = NULL
                WHERE "Code" IN ({inList});
                """);
        }
    }
}
