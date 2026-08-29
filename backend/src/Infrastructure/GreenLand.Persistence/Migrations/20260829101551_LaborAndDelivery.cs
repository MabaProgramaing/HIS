using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LaborAndDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LaborRecords",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PregnancyRecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    MembranesRupturedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CancelledReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_LaborRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LaborRecords_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LaborRecords_PregnancyRecords_PregnancyRecordId",
                        column: x => x.PregnancyRecordId,
                        principalSchema: "emr",
                        principalTable: "PregnancyRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryRecords",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LaborRecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    PregnancyRecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    DeliveredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Mode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Perineum = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    PlacentaComplete = table.Column<bool>(type: "boolean", nullable: true),
                    EstimatedBloodLossMl = table.Column<int>(type: "integer", nullable: true),
                    AttendedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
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
                    table.PrimaryKey("PK_DeliveryRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeliveryRecords_LaborRecords_LaborRecordId",
                        column: x => x.LaborRecordId,
                        principalSchema: "emr",
                        principalTable: "LaborRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LaborObservations",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LaborRecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    ObservedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CervicalDilationCm = table.Column<int>(type: "integer", nullable: true),
                    DescentFifthsPalpable = table.Column<int>(type: "integer", nullable: true),
                    FetalHeartRate = table.Column<int>(type: "integer", nullable: true),
                    ContractionsPerTenMinutes = table.Column<int>(type: "integer", nullable: true),
                    ContractionDurationSeconds = table.Column<int>(type: "integer", nullable: true),
                    Liquor = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    MouldingGrade = table.Column<int>(type: "integer", nullable: true),
                    MaternalPulse = table.Column<int>(type: "integer", nullable: true),
                    MaternalSystolicBp = table.Column<int>(type: "integer", nullable: true),
                    MaternalDiastolicBp = table.Column<int>(type: "integer", nullable: true),
                    MaternalTemperatureCelsius = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    RecordedBy = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_LaborObservations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LaborObservations_LaborRecords_LaborRecordId",
                        column: x => x.LaborRecordId,
                        principalSchema: "emr",
                        principalTable: "LaborRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "NewbornRecords",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DeliveryRecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    BirthOrder = table.Column<int>(type: "integer", nullable: false),
                    Sex = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    BirthWeightGrams = table.Column<int>(type: "integer", nullable: true),
                    ApgarAt1Minute = table.Column<int>(type: "integer", nullable: true),
                    ApgarAt5Minutes = table.Column<int>(type: "integer", nullable: true),
                    ApgarAt10Minutes = table.Column<int>(type: "integer", nullable: true),
                    ResuscitationRequired = table.Column<bool>(type: "boolean", nullable: false),
                    NewbornPatientId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_NewbornRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NewbornRecords_DeliveryRecords_DeliveryRecordId",
                        column: x => x.DeliveryRecordId,
                        principalSchema: "emr",
                        principalTable: "DeliveryRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryRecords_LaborRecordId",
                schema: "emr",
                table: "DeliveryRecords",
                column: "LaborRecordId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryRecords_PatientId",
                schema: "emr",
                table: "DeliveryRecords",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_LaborObservations_LaborRecordId_ObservedAt",
                schema: "emr",
                table: "LaborObservations",
                columns: new[] { "LaborRecordId", "ObservedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LaborRecords_PatientId",
                schema: "emr",
                table: "LaborRecords",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_LaborRecords_PregnancyRecordId_Status",
                schema: "emr",
                table: "LaborRecords",
                columns: new[] { "PregnancyRecordId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_NewbornRecords_DeliveryRecordId_BirthOrder",
                schema: "emr",
                table: "NewbornRecords",
                columns: new[] { "DeliveryRecordId", "BirthOrder" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LaborObservations",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "NewbornRecords",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "DeliveryRecords",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "LaborRecords",
                schema: "emr");
        }
    }
}
