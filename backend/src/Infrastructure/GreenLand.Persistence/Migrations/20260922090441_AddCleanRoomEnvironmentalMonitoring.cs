using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCleanRoomEnvironmentalMonitoring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CleanRoomWorkAreaId",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CleanRoomWorkAreas",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    IsoClass = table.Column<int>(type: "integer", nullable: true),
                    ReadingValidityMinutes = table.Column<int>(type: "integer", nullable: false),
                    BlocksReleaseWithoutReading = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_CleanRoomWorkAreas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CleanRoomWorkAreas_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EnvironmentalLimits",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CleanRoomWorkAreaId = table.Column<Guid>(type: "uuid", nullable: false),
                    Parameter = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Minimum = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    Maximum = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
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
                    table.PrimaryKey("PK_EnvironmentalLimits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EnvironmentalLimits_CleanRoomWorkAreas_CleanRoomWorkAreaId",
                        column: x => x.CleanRoomWorkAreaId,
                        principalSchema: "pharmacy",
                        principalTable: "CleanRoomWorkAreas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EnvironmentalReadings",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CleanRoomWorkAreaId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsWithinLimits = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_EnvironmentalReadings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EnvironmentalReadings_AppUsers_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EnvironmentalReadings_CleanRoomWorkAreas_CleanRoomWorkAreaId",
                        column: x => x.CleanRoomWorkAreaId,
                        principalSchema: "pharmacy",
                        principalTable: "CleanRoomWorkAreas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EnvironmentalExcursions",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CleanRoomWorkAreaId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExcursionNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DetectedByReadingId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ResolvedByReadingId = table.Column<Guid>(type: "uuid", nullable: true),
                    Decision = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    DecidedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecisionNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_EnvironmentalExcursions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EnvironmentalExcursions_AppUsers_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EnvironmentalExcursions_CleanRoomWorkAreas_CleanRoomWorkAre~",
                        column: x => x.CleanRoomWorkAreaId,
                        principalSchema: "pharmacy",
                        principalTable: "CleanRoomWorkAreas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EnvironmentalExcursions_EnvironmentalReadings_DetectedByRea~",
                        column: x => x.DetectedByReadingId,
                        principalSchema: "pharmacy",
                        principalTable: "EnvironmentalReadings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EnvironmentalExcursions_EnvironmentalReadings_ResolvedByRea~",
                        column: x => x.ResolvedByReadingId,
                        principalSchema: "pharmacy",
                        principalTable: "EnvironmentalReadings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EnvironmentalReadingValues",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EnvironmentalReadingId = table.Column<Guid>(type: "uuid", nullable: false),
                    Parameter = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Value = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    IsBreach = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_EnvironmentalReadingValues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EnvironmentalReadingValues_EnvironmentalReadings_Environmen~",
                        column: x => x.EnvironmentalReadingId,
                        principalSchema: "pharmacy",
                        principalTable: "EnvironmentalReadings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EnvironmentalExcursionPreparations",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EnvironmentalExcursionId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompoundedPreparationId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchNumber = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    StatusAtSweep = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    WasQuarantined = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_EnvironmentalExcursionPreparations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EnvironmentalExcursionPreparations_CompoundedPreparations_C~",
                        column: x => x.CompoundedPreparationId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundedPreparations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EnvironmentalExcursionPreparations_EnvironmentalExcursions_~",
                        column: x => x.EnvironmentalExcursionId,
                        principalSchema: "pharmacy",
                        principalTable: "EnvironmentalExcursions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompoundedPreparations_CleanRoomWorkAreaId",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                column: "CleanRoomWorkAreaId");

            migrationBuilder.CreateIndex(
                name: "IX_CleanRoomWorkAreas_PharmacyLocationId_Code",
                schema: "pharmacy",
                table: "CleanRoomWorkAreas",
                columns: new[] { "PharmacyLocationId", "Code" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_EnvironmentalExcursionPreparations_CompoundedPreparationId",
                schema: "pharmacy",
                table: "EnvironmentalExcursionPreparations",
                column: "CompoundedPreparationId");

            migrationBuilder.CreateIndex(
                name: "IX_EnvironmentalExcursionPreparations_EnvironmentalExcursionId~",
                schema: "pharmacy",
                table: "EnvironmentalExcursionPreparations",
                columns: new[] { "EnvironmentalExcursionId", "CompoundedPreparationId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_EnvironmentalExcursions_CleanRoomWorkAreaId",
                schema: "pharmacy",
                table: "EnvironmentalExcursions",
                column: "CleanRoomWorkAreaId",
                unique: true,
                filter: "\"EndedAt\" IS NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_EnvironmentalExcursions_DecidedByUserId",
                schema: "pharmacy",
                table: "EnvironmentalExcursions",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EnvironmentalExcursions_Decision",
                schema: "pharmacy",
                table: "EnvironmentalExcursions",
                column: "Decision");

            migrationBuilder.CreateIndex(
                name: "IX_EnvironmentalExcursions_DetectedByReadingId",
                schema: "pharmacy",
                table: "EnvironmentalExcursions",
                column: "DetectedByReadingId");

            migrationBuilder.CreateIndex(
                name: "IX_EnvironmentalExcursions_ExcursionNumber",
                schema: "pharmacy",
                table: "EnvironmentalExcursions",
                column: "ExcursionNumber",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_EnvironmentalExcursions_ResolvedByReadingId",
                schema: "pharmacy",
                table: "EnvironmentalExcursions",
                column: "ResolvedByReadingId");

            migrationBuilder.CreateIndex(
                name: "IX_EnvironmentalLimits_CleanRoomWorkAreaId_Parameter",
                schema: "pharmacy",
                table: "EnvironmentalLimits",
                columns: new[] { "CleanRoomWorkAreaId", "Parameter" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_EnvironmentalReadings_CleanRoomWorkAreaId_RecordedAt",
                schema: "pharmacy",
                table: "EnvironmentalReadings",
                columns: new[] { "CleanRoomWorkAreaId", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_EnvironmentalReadings_RecordedByUserId",
                schema: "pharmacy",
                table: "EnvironmentalReadings",
                column: "RecordedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EnvironmentalReadingValues_EnvironmentalReadingId",
                schema: "pharmacy",
                table: "EnvironmentalReadingValues",
                column: "EnvironmentalReadingId");

            migrationBuilder.AddForeignKey(
                name: "FK_CompoundedPreparations_CleanRoomWorkAreas_CleanRoomWorkArea~",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                column: "CleanRoomWorkAreaId",
                principalSchema: "pharmacy",
                principalTable: "CleanRoomWorkAreas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CompoundedPreparations_CleanRoomWorkAreas_CleanRoomWorkArea~",
                schema: "pharmacy",
                table: "CompoundedPreparations");

            migrationBuilder.DropTable(
                name: "EnvironmentalExcursionPreparations",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "EnvironmentalLimits",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "EnvironmentalReadingValues",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "EnvironmentalExcursions",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "EnvironmentalReadings",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "CleanRoomWorkAreas",
                schema: "pharmacy");

            migrationBuilder.DropIndex(
                name: "IX_CompoundedPreparations_CleanRoomWorkAreaId",
                schema: "pharmacy",
                table: "CompoundedPreparations");

            migrationBuilder.DropColumn(
                name: "CleanRoomWorkAreaId",
                schema: "pharmacy",
                table: "CompoundedPreparations");
        }
    }
}
