using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHrMultiHospitalLocalization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "FacilityBankAccountId",
                schema: "hr",
                table: "PayrollBankBatches",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "EndOfServicePolicies",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    DaysPerYear = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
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
                    table.PrimaryKey("PK_EndOfServicePolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EndOfServicePolicies_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FacilityBankAccounts",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: false),
                    BankName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AccountNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Iban = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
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
                    table.PrimaryKey("PK_FacilityBankAccounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FacilityBankAccounts_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NumberingSequences",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    SequenceType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Prefix = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    NextValue = table.Column<int>(type: "integer", nullable: false),
                    Padding = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_NumberingSequences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NumberingSequences_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PayrollBankBatches_FacilityBankAccountId",
                schema: "hr",
                table: "PayrollBankBatches",
                column: "FacilityBankAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_EndOfServicePolicies_FacilityId",
                schema: "hr",
                table: "EndOfServicePolicies",
                column: "FacilityId");

            migrationBuilder.CreateIndex(
                name: "IX_EndOfServicePolicies_IsDeleted",
                schema: "hr",
                table: "EndOfServicePolicies",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_FacilityBankAccounts_FacilityId",
                schema: "hr",
                table: "FacilityBankAccounts",
                column: "FacilityId");

            migrationBuilder.CreateIndex(
                name: "IX_FacilityBankAccounts_IsDeleted",
                schema: "hr",
                table: "FacilityBankAccounts",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_NumberingSequences_FacilityId",
                schema: "hr",
                table: "NumberingSequences",
                column: "FacilityId");

            migrationBuilder.CreateIndex(
                name: "IX_NumberingSequences_IsDeleted",
                schema: "hr",
                table: "NumberingSequences",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_NumberingSequences_SequenceType_FacilityId",
                schema: "hr",
                table: "NumberingSequences",
                columns: new[] { "SequenceType", "FacilityId" });

            migrationBuilder.AddForeignKey(
                name: "FK_PayrollBankBatches_FacilityBankAccounts_FacilityBankAccount~",
                schema: "hr",
                table: "PayrollBankBatches",
                column: "FacilityBankAccountId",
                principalSchema: "hr",
                principalTable: "FacilityBankAccounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PayrollBankBatches_FacilityBankAccounts_FacilityBankAccount~",
                schema: "hr",
                table: "PayrollBankBatches");

            migrationBuilder.DropTable(
                name: "EndOfServicePolicies",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "FacilityBankAccounts",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "NumberingSequences",
                schema: "hr");

            migrationBuilder.DropIndex(
                name: "IX_PayrollBankBatches_FacilityBankAccountId",
                schema: "hr",
                table: "PayrollBankBatches");

            migrationBuilder.DropColumn(
                name: "FacilityBankAccountId",
                schema: "hr",
                table: "PayrollBankBatches");
        }
    }
}
