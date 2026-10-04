using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClinicQueue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClinicQueueEntries",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClinicDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    DepartmentItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Department = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    AppointmentStartAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    TicketNumber = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ArrivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CalledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CallCount = table.Column<int>(type: "integer", nullable: false),
                    RoomItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Room = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_ClinicQueueEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClinicQueueEntries_AppUsers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicQueueEntries_Appointments_AppointmentId",
                        column: x => x.AppointmentId,
                        principalSchema: "emr",
                        principalTable: "Appointments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicQueueEntries_ClinicalCatalogItems_DepartmentItemId",
                        column: x => x.DepartmentItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicQueueEntries_ClinicalCatalogItems_RoomItemId",
                        column: x => x.RoomItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicQueueEntries_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicQueueEntries_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicQueueEntries_AppointmentId",
                schema: "emr",
                table: "ClinicQueueEntries",
                column: "AppointmentId",
                unique: true,
                filter: "\"AppointmentId\" IS NOT NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicQueueEntries_ClinicDate_Status",
                schema: "emr",
                table: "ClinicQueueEntries",
                columns: new[] { "ClinicDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicQueueEntries_DepartmentItemId",
                schema: "emr",
                table: "ClinicQueueEntries",
                column: "DepartmentItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicQueueEntries_EncounterId",
                schema: "emr",
                table: "ClinicQueueEntries",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicQueueEntries_IsDeleted",
                schema: "emr",
                table: "ClinicQueueEntries",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicQueueEntries_PatientId",
                schema: "emr",
                table: "ClinicQueueEntries",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicQueueEntries_Provider_Day_Ticket",
                schema: "emr",
                table: "ClinicQueueEntries",
                columns: new[] { "ProviderId", "ClinicDate", "TicketNumber" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicQueueEntries_RoomItemId",
                schema: "emr",
                table: "ClinicQueueEntries",
                column: "RoomItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClinicQueueEntries",
                schema: "emr");
        }
    }
}
