using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NumberingSequenceUniqueness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NumberingSequences_SequenceType_FacilityId",
                schema: "hr",
                table: "NumberingSequences");

            // Any database that ever lost the race the old pre-check could not stop holds duplicate rows, and
            // CREATE UNIQUE INDEX does not skip them -- it fails, and takes the deployment with it. So they are
            // merged first, in the same migration. Idempotent: zero rows changed on a database with none, which
            // was true of every database reachable when this shipped. See NumberingSequenceDuplicateMerge for
            // which row survives and why, and the test that runs this exact statement against planted duplicates.
            migrationBuilder.Sql(NumberingSequenceDuplicateMerge.Sql);

            migrationBuilder.CreateIndex(
                name: "IX_NumberingSequences_SequenceType_FacilityId",
                schema: "hr",
                table: "NumberingSequences",
                columns: new[] { "SequenceType", "FacilityId" },
                unique: true,
                filter: "\"IsDeleted\" = false")
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <summary>
        /// Restores the plain non-unique index. It deliberately does NOT restore rows the merge above
        /// soft-deleted: re-activating two sequences for one type would put back the ambiguity, and a rollback
        /// of the constraint is not a reason to re-create the data it was added to prevent. The rows are still
        /// there, marked IsDeleted with DeletedBy = 'HIS-239 duplicate merge'.
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NumberingSequences_SequenceType_FacilityId",
                schema: "hr",
                table: "NumberingSequences");

            migrationBuilder.CreateIndex(
                name: "IX_NumberingSequences_SequenceType_FacilityId",
                schema: "hr",
                table: "NumberingSequences",
                columns: new[] { "SequenceType", "FacilityId" });
        }
    }
}
