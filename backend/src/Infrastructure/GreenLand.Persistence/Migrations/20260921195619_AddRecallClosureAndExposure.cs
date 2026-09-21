using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRecallClosureAndExposure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AcknowledgedAt",
                schema: "pharmacy",
                table: "RecallFollowUps",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AcknowledgedByUserId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AttachmentId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExposureKind",
                schema: "pharmacy",
                table: "RecallFollowUps",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "FloorStockReplenishmentLineId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MedicationKitId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RetrievedQuantity",
                schema: "pharmacy",
                table: "RecallFollowUps",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "WardId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "QuantityQuarantined",
                schema: "inventory",
                table: "ProductRecallLots",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "QuarantineTransactionId",
                schema: "inventory",
                table: "ProductRecallLots",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "QuarantinedAt",
                schema: "inventory",
                table: "ProductRecallLots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_AcknowledgedByUserId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "AcknowledgedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_AttachmentId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "AttachmentId");

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_FloorStockReplenishmentLineId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "FloorStockReplenishmentLineId");

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_MedicationKitId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "MedicationKitId");

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_ProductRecallId_FloorStockReplenishmentLine~",
                schema: "pharmacy",
                table: "RecallFollowUps",
                columns: new[] { "ProductRecallId", "FloorStockReplenishmentLineId" },
                unique: true,
                filter: "\"FloorStockReplenishmentLineId\" IS NOT NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_ProductRecallId_MedicationKitId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                columns: new[] { "ProductRecallId", "MedicationKitId" },
                unique: true,
                filter: "\"MedicationKitId\" IS NOT NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_ProductRecallId_WardId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                columns: new[] { "ProductRecallId", "WardId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_WardId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "WardId");

            migrationBuilder.AddForeignKey(
                name: "FK_RecallFollowUps_AppUsers_AcknowledgedByUserId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "AcknowledgedByUserId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RecallFollowUps_FloorStockReplenishmentLines_FloorStockRepl~",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "FloorStockReplenishmentLineId",
                principalSchema: "pharmacy",
                principalTable: "FloorStockReplenishmentLines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RecallFollowUps_MedicationKits_MedicationKitId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "MedicationKitId",
                principalSchema: "pharmacy",
                principalTable: "MedicationKits",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RecallFollowUps_PharmacyAttachments_AttachmentId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "AttachmentId",
                principalSchema: "pharmacy",
                principalTable: "PharmacyAttachments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RecallFollowUps_Wards_WardId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "WardId",
                principalSchema: "emr",
                principalTable: "Wards",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RecallFollowUps_AppUsers_AcknowledgedByUserId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropForeignKey(
                name: "FK_RecallFollowUps_FloorStockReplenishmentLines_FloorStockRepl~",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropForeignKey(
                name: "FK_RecallFollowUps_MedicationKits_MedicationKitId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropForeignKey(
                name: "FK_RecallFollowUps_PharmacyAttachments_AttachmentId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropForeignKey(
                name: "FK_RecallFollowUps_Wards_WardId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropIndex(
                name: "IX_RecallFollowUps_AcknowledgedByUserId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropIndex(
                name: "IX_RecallFollowUps_AttachmentId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropIndex(
                name: "IX_RecallFollowUps_FloorStockReplenishmentLineId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropIndex(
                name: "IX_RecallFollowUps_MedicationKitId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropIndex(
                name: "IX_RecallFollowUps_ProductRecallId_FloorStockReplenishmentLine~",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropIndex(
                name: "IX_RecallFollowUps_ProductRecallId_MedicationKitId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropIndex(
                name: "IX_RecallFollowUps_ProductRecallId_WardId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropIndex(
                name: "IX_RecallFollowUps_WardId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropColumn(
                name: "AcknowledgedAt",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropColumn(
                name: "AcknowledgedByUserId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropColumn(
                name: "AttachmentId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropColumn(
                name: "ExposureKind",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropColumn(
                name: "FloorStockReplenishmentLineId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropColumn(
                name: "MedicationKitId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropColumn(
                name: "RetrievedQuantity",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropColumn(
                name: "WardId",
                schema: "pharmacy",
                table: "RecallFollowUps");

            migrationBuilder.DropColumn(
                name: "QuantityQuarantined",
                schema: "inventory",
                table: "ProductRecallLots");

            migrationBuilder.DropColumn(
                name: "QuarantineTransactionId",
                schema: "inventory",
                table: "ProductRecallLots");

            migrationBuilder.DropColumn(
                name: "QuarantinedAt",
                schema: "inventory",
                table: "ProductRecallLots");
        }
    }
}
