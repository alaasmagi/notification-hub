using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class LocalizedTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // One template per (NotificationTypeId, Channel, Tenant): keep the en row, otherwise the oldest one.
            migrationBuilder.Sql("""
                DELETE FROM "notification"."Templates" t
                WHERE t."Id" NOT IN (
                    SELECT DISTINCT ON ("NotificationTypeId", "Channel", "Tenant") "Id"
                    FROM "notification"."Templates"
                    ORDER BY "NotificationTypeId", "Channel", "Tenant", ("LanguageCode" = 'en') DESC, "CreatedAt", "Id"
                );
                """);

            migrationBuilder.DropIndex(
                name: "IX_Templates_NotificationTypeId_Channel_Tenant_LanguageCode",
                schema: "notification",
                table: "Templates");

            migrationBuilder.DropColumn(
                name: "LanguageCode",
                schema: "notification",
                table: "Templates");

            migrationBuilder.CreateTable(
                name: "TemplateTranslations",
                schema: "notification",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    LanguageCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Value = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemplateTranslations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TemplateTranslations_Templates_TemplateId",
                        column: x => x.TemplateId,
                        principalSchema: "notification",
                        principalTable: "Templates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Templates_NotificationTypeId_Channel_Tenant",
                schema: "notification",
                table: "Templates",
                columns: new[] { "NotificationTypeId", "Channel", "Tenant" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TemplateTranslations_TemplateId_LanguageCode_Key",
                schema: "notification",
                table: "TemplateTranslations",
                columns: new[] { "TemplateId", "LanguageCode", "Key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TemplateTranslations",
                schema: "notification");

            migrationBuilder.DropIndex(
                name: "IX_Templates_NotificationTypeId_Channel_Tenant",
                schema: "notification",
                table: "Templates");

            migrationBuilder.AddColumn<string>(
                name: "LanguageCode",
                schema: "notification",
                table: "Templates",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "en");

            migrationBuilder.CreateIndex(
                name: "IX_Templates_NotificationTypeId_Channel_Tenant_LanguageCode",
                schema: "notification",
                table: "Templates",
                columns: new[] { "NotificationTypeId", "Channel", "Tenant", "LanguageCode" },
                unique: true);
        }
    }
}
