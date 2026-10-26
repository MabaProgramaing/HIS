using System;
using GreenLand.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <summary>
    /// Takes the physiotherapy assessment back out (it was reverted): drops the table
    /// <c>PhysiotherapyAssessments</c> created. Kept as its own migration rather than deleting that one, because it
    /// had already been applied; Down recreates the table exactly as it was.
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261026120000_RemovePhysiotherapyAssessments")]
    public partial class RemovePhysiotherapyAssessments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PhysiotherapyAssessments",
                schema: "emr");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PhysiotherapyAssessments",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: false),
                    SchemaVersion = table.Column<int>(type: "integer", nullable: false),
                    ContentJson = table.Column<string>(type: "jsonb", nullable: false),
                    AssessedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    AssessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhysiotherapyAssessments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PhysiotherapyAssessments_AppUsers_AssessedBy",
                        column: x => x.AssessedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PhysiotherapyAssessments_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PhysiotherapyAssessments_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PhysiotherapyAssessments_AssessedBy",
                schema: "emr",
                table: "PhysiotherapyAssessments",
                column: "AssessedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PhysiotherapyAssessments_EncounterId",
                schema: "emr",
                table: "PhysiotherapyAssessments",
                column: "EncounterId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PhysiotherapyAssessments_PatientId",
                schema: "emr",
                table: "PhysiotherapyAssessments",
                column: "PatientId");
        }
    }
}
