using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyAttachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PharmacyAttachments",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerType = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Classification = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    SupersededByAttachmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    FileName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    StorageProvider = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    StorageKey = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    ScanStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: true),
                    UploadedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UploadedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_PharmacyAttachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyAttachments_AppUsers_UploadedByUserId",
                        column: x => x.UploadedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyAttachments_PharmacyAttachments_SupersededByAttachm~",
                        column: x => x.SupersededByAttachmentId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyAttachments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PharmacyAttachmentDownloads",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyAttachmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    DownloadedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    HashVerified = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_PharmacyAttachmentDownloads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyAttachmentDownloads_AppUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyAttachmentDownloads_PharmacyAttachments_PharmacyAtt~",
                        column: x => x.PharmacyAttachmentId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyAttachments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAttachmentDownloads_PharmacyAttachmentId_Downloaded~",
                schema: "pharmacy",
                table: "PharmacyAttachmentDownloads",
                columns: new[] { "PharmacyAttachmentId", "DownloadedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAttachmentDownloads_UserId",
                schema: "pharmacy",
                table: "PharmacyAttachmentDownloads",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAttachments_Classification",
                schema: "pharmacy",
                table: "PharmacyAttachments",
                column: "Classification");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAttachments_OwnerType_OwnerId",
                schema: "pharmacy",
                table: "PharmacyAttachments",
                columns: new[] { "OwnerType", "OwnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAttachments_OwnerType_OwnerId_Classification_Version",
                schema: "pharmacy",
                table: "PharmacyAttachments",
                columns: new[] { "OwnerType", "OwnerId", "Classification", "Version" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAttachments_SupersededByAttachmentId",
                schema: "pharmacy",
                table: "PharmacyAttachments",
                column: "SupersededByAttachmentId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAttachments_UploadedByUserId",
                schema: "pharmacy",
                table: "PharmacyAttachments",
                column: "UploadedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PharmacyAttachmentDownloads",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PharmacyAttachments",
                schema: "pharmacy");
        }
    }
}
