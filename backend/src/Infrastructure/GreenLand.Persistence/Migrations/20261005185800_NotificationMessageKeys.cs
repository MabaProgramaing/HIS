using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NotificationMessageKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BodyKey",
                schema: "workflow",
                table: "WorkflowNotifications",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MessageParams",
                schema: "workflow",
                table: "WorkflowNotifications",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TitleKey",
                schema: "workflow",
                table: "WorkflowNotifications",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BodyKey",
                schema: "workflow",
                table: "WorkflowNotifications");

            migrationBuilder.DropColumn(
                name: "MessageParams",
                schema: "workflow",
                table: "WorkflowNotifications");

            migrationBuilder.DropColumn(
                name: "TitleKey",
                schema: "workflow",
                table: "WorkflowNotifications");
        }
    }
}
