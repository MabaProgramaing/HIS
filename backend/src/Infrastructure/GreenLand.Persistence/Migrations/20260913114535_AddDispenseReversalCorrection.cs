using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDispenseReversalCorrection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReversalReason",
                schema: "pharmacy",
                table: "Dispenses",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversalWitnessUserId",
                schema: "pharmacy",
                table: "Dispenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReversedAt",
                schema: "pharmacy",
                table: "Dispenses",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversedByUserId",
                schema: "pharmacy",
                table: "Dispenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Dispenses_ReversalWitnessUserId",
                schema: "pharmacy",
                table: "Dispenses",
                column: "ReversalWitnessUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Dispenses_ReversedByUserId",
                schema: "pharmacy",
                table: "Dispenses",
                column: "ReversedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Dispenses_AppUsers_ReversalWitnessUserId",
                schema: "pharmacy",
                table: "Dispenses",
                column: "ReversalWitnessUserId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Dispenses_AppUsers_ReversedByUserId",
                schema: "pharmacy",
                table: "Dispenses",
                column: "ReversedByUserId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Dispenses_AppUsers_ReversalWitnessUserId",
                schema: "pharmacy",
                table: "Dispenses");

            migrationBuilder.DropForeignKey(
                name: "FK_Dispenses_AppUsers_ReversedByUserId",
                schema: "pharmacy",
                table: "Dispenses");

            migrationBuilder.DropIndex(
                name: "IX_Dispenses_ReversalWitnessUserId",
                schema: "pharmacy",
                table: "Dispenses");

            migrationBuilder.DropIndex(
                name: "IX_Dispenses_ReversedByUserId",
                schema: "pharmacy",
                table: "Dispenses");

            migrationBuilder.DropColumn(
                name: "ReversalReason",
                schema: "pharmacy",
                table: "Dispenses");

            migrationBuilder.DropColumn(
                name: "ReversalWitnessUserId",
                schema: "pharmacy",
                table: "Dispenses");

            migrationBuilder.DropColumn(
                name: "ReversedAt",
                schema: "pharmacy",
                table: "Dispenses");

            migrationBuilder.DropColumn(
                name: "ReversedByUserId",
                schema: "pharmacy",
                table: "Dispenses");
        }
    }
}
