using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHrEmployeePreferencesAndStaffingPools : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EmployeePreferences",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    PreferredOrgUnitId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_EmployeePreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeePreferences_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EmployeePreferences_OrgUnits_PreferredOrgUnitId",
                        column: x => x.PreferredOrgUnitId,
                        principalSchema: "hr",
                        principalTable: "OrgUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StaffingPools",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_StaffingPools", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EmployeePreferredDaysOff",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeePreferenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    DayOfWeek = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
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
                    table.PrimaryKey("PK_EmployeePreferredDaysOff", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeePreferredDaysOff_EmployeePreferences_EmployeePrefer~",
                        column: x => x.EmployeePreferenceId,
                        principalSchema: "hr",
                        principalTable: "EmployeePreferences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EmployeePreferredShifts",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeePreferenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShiftId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_EmployeePreferredShifts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeePreferredShifts_EmployeePreferences_EmployeePrefere~",
                        column: x => x.EmployeePreferenceId,
                        principalSchema: "hr",
                        principalTable: "EmployeePreferences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EmployeePreferredShifts_Shifts_ShiftId",
                        column: x => x.ShiftId,
                        principalSchema: "hr",
                        principalTable: "Shifts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeUnavailablePeriods",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeePreferenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_EmployeeUnavailablePeriods", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeeUnavailablePeriods_EmployeePreferences_EmployeePref~",
                        column: x => x.EmployeePreferenceId,
                        principalSchema: "hr",
                        principalTable: "EmployeePreferences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StaffingPoolEligibleDepartments",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StaffingPoolId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrgUnitId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_StaffingPoolEligibleDepartments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StaffingPoolEligibleDepartments_OrgUnits_OrgUnitId",
                        column: x => x.OrgUnitId,
                        principalSchema: "hr",
                        principalTable: "OrgUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffingPoolEligibleDepartments_StaffingPools_StaffingPoolId",
                        column: x => x.StaffingPoolId,
                        principalSchema: "hr",
                        principalTable: "StaffingPools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StaffingPoolMembers",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StaffingPoolId = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    JoinedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_StaffingPoolMembers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StaffingPoolMembers_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffingPoolMembers_StaffingPools_StaffingPoolId",
                        column: x => x.StaffingPoolId,
                        principalSchema: "hr",
                        principalTable: "StaffingPools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeePreferences_EmployeeId",
                schema: "hr",
                table: "EmployeePreferences",
                column: "EmployeeId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeePreferences_IsDeleted",
                schema: "hr",
                table: "EmployeePreferences",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeePreferences_PreferredOrgUnitId",
                schema: "hr",
                table: "EmployeePreferences",
                column: "PreferredOrgUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeePreferredDaysOff_EmployeePreferenceId",
                schema: "hr",
                table: "EmployeePreferredDaysOff",
                column: "EmployeePreferenceId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeePreferredDaysOff_IsDeleted",
                schema: "hr",
                table: "EmployeePreferredDaysOff",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeePreferredShifts_EmployeePreferenceId",
                schema: "hr",
                table: "EmployeePreferredShifts",
                column: "EmployeePreferenceId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeePreferredShifts_IsDeleted",
                schema: "hr",
                table: "EmployeePreferredShifts",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeePreferredShifts_ShiftId",
                schema: "hr",
                table: "EmployeePreferredShifts",
                column: "ShiftId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeUnavailablePeriods_EmployeePreferenceId",
                schema: "hr",
                table: "EmployeeUnavailablePeriods",
                column: "EmployeePreferenceId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeUnavailablePeriods_IsDeleted",
                schema: "hr",
                table: "EmployeeUnavailablePeriods",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_StaffingPoolEligibleDepartments_IsDeleted",
                schema: "hr",
                table: "StaffingPoolEligibleDepartments",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_StaffingPoolEligibleDepartments_OrgUnitId",
                schema: "hr",
                table: "StaffingPoolEligibleDepartments",
                column: "OrgUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffingPoolEligibleDepartments_StaffingPoolId_OrgUnitId",
                schema: "hr",
                table: "StaffingPoolEligibleDepartments",
                columns: new[] { "StaffingPoolId", "OrgUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_StaffingPoolMembers_EmployeeId",
                schema: "hr",
                table: "StaffingPoolMembers",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffingPoolMembers_IsDeleted",
                schema: "hr",
                table: "StaffingPoolMembers",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_StaffingPoolMembers_StaffingPoolId",
                schema: "hr",
                table: "StaffingPoolMembers",
                column: "StaffingPoolId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffingPools_IsDeleted",
                schema: "hr",
                table: "StaffingPools",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_StaffingPools_Name",
                schema: "hr",
                table: "StaffingPools",
                column: "Name");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmployeePreferredDaysOff",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "EmployeePreferredShifts",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "EmployeeUnavailablePeriods",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "StaffingPoolEligibleDepartments",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "StaffingPoolMembers",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "EmployeePreferences",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "StaffingPools",
                schema: "hr");
        }
    }
}
