using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCommitteeAgendaItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CommitteeAgendaItems",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CommitteeMeetingId = table.Column<Guid>(type: "uuid", nullable: false),
                    CaseReferenceType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CaseReferenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CommitteeDecisionId = table.Column<Guid>(type: "uuid", nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_CommitteeAgendaItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommitteeAgendaItems_CommitteeDecisions_CommitteeDecisionId",
                        column: x => x.CommitteeDecisionId,
                        principalSchema: "hr",
                        principalTable: "CommitteeDecisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommitteeAgendaItems_CommitteeMeetings_CommitteeMeetingId",
                        column: x => x.CommitteeMeetingId,
                        principalSchema: "hr",
                        principalTable: "CommitteeMeetings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CommitteeAgendaItems_CaseReferenceType_CaseReferenceId",
                schema: "hr",
                table: "CommitteeAgendaItems",
                columns: new[] { "CaseReferenceType", "CaseReferenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CommitteeAgendaItems_CommitteeDecisionId",
                schema: "hr",
                table: "CommitteeAgendaItems",
                column: "CommitteeDecisionId");

            migrationBuilder.CreateIndex(
                name: "IX_CommitteeAgendaItems_CommitteeMeetingId_CaseReferenceType_C~",
                schema: "hr",
                table: "CommitteeAgendaItems",
                columns: new[] { "CommitteeMeetingId", "CaseReferenceType", "CaseReferenceId" },
                unique: true,
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommitteeAgendaItems",
                schema: "hr");
        }
    }
}
