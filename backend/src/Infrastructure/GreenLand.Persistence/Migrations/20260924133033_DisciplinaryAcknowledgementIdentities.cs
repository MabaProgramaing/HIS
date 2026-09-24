using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DisciplinaryAcknowledgementIdentities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AcknowledgedByEmployeeId",
                schema: "hr",
                table: "DisciplinaryActions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AcknowledgementRecordedByUserId",
                schema: "hr",
                table: "DisciplinaryActions",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AcknowledgedByEmployeeId",
                schema: "hr",
                table: "DisciplinaryActions");

            migrationBuilder.DropColumn(
                name: "AcknowledgementRecordedByUserId",
                schema: "hr",
                table: "DisciplinaryActions");
        }
    }
}
