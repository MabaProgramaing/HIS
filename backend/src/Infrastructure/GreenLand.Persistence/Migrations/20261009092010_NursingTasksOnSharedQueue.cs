using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NursingTasksOnSharedQueue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ChargeNurseId",
                schema: "emr",
                table: "Wards",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ChargeNurseSince",
                schema: "emr",
                table: "Wards",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "NursingTaskTypeSettings",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TaskTypeItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    GraceMinutes = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_NursingTaskTypeSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NursingTaskTypeSettings_ClinicalCatalogItems_TaskTypeItemId",
                        column: x => x.TaskTypeItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QueueTasks",
                schema: "workflow",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceModule = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SourceEntityType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SourceEntityId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    QueueKey = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    TaskTypeItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Instructions = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    DueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    GraceMinutes = table.Column<int>(type: "integer", nullable: false),
                    AssigneeId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ClaimedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CompletionNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CancelledBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CancellationReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    CancellationReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    RepeatEveryMinutes = table.Column<int>(type: "integer", nullable: true),
                    RepeatUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SeriesId = table.Column<Guid>(type: "uuid", nullable: false),
                    EscalationLevel = table.Column<int>(type: "integer", nullable: false),
                    OverdueNotifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EscalatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeepLink = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_QueueTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QueueTasks_AppUsers_AssigneeId",
                        column: x => x.AssigneeId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QueueTasks_AppUsers_CancelledBy",
                        column: x => x.CancelledBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QueueTasks_AppUsers_CompletedBy",
                        column: x => x.CompletedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Wards_ChargeNurseId",
                schema: "emr",
                table: "Wards",
                column: "ChargeNurseId");

            migrationBuilder.CreateIndex(
                name: "IX_NursingTaskTypeSettings_TaskTypeItemId",
                schema: "emr",
                table: "NursingTaskTypeSettings",
                column: "TaskTypeItemId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_QueueTasks_AssigneeId_Status",
                schema: "workflow",
                table: "QueueTasks",
                columns: new[] { "AssigneeId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_QueueTasks_CancelledBy",
                schema: "workflow",
                table: "QueueTasks",
                column: "CancelledBy");

            migrationBuilder.CreateIndex(
                name: "IX_QueueTasks_CompletedBy",
                schema: "workflow",
                table: "QueueTasks",
                column: "CompletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_QueueTasks_IsDeleted",
                schema: "workflow",
                table: "QueueTasks",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_QueueTasks_QueueKey_Status_DueAt",
                schema: "workflow",
                table: "QueueTasks",
                columns: new[] { "QueueKey", "Status", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "IX_QueueTasks_SeriesId",
                schema: "workflow",
                table: "QueueTasks",
                column: "SeriesId");

            migrationBuilder.CreateIndex(
                name: "IX_QueueTasks_SourceModule_SourceEntityType_SourceEntityId",
                schema: "workflow",
                table: "QueueTasks",
                columns: new[] { "SourceModule", "SourceEntityType", "SourceEntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_QueueTasks_Status_DueAt",
                schema: "workflow",
                table: "QueueTasks",
                columns: new[] { "Status", "DueAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_Wards_AppUsers_ChargeNurseId",
                schema: "emr",
                table: "Wards",
                column: "ChargeNurseId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Wards_AppUsers_ChargeNurseId",
                schema: "emr",
                table: "Wards");

            migrationBuilder.DropTable(
                name: "NursingTaskTypeSettings",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "QueueTasks",
                schema: "workflow");

            migrationBuilder.DropIndex(
                name: "IX_Wards_ChargeNurseId",
                schema: "emr",
                table: "Wards");

            migrationBuilder.DropColumn(
                name: "ChargeNurseId",
                schema: "emr",
                table: "Wards");

            migrationBuilder.DropColumn(
                name: "ChargeNurseSince",
                schema: "emr",
                table: "Wards");
        }
    }
}
