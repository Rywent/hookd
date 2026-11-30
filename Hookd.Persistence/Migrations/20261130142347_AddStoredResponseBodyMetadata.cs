using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hookd.Persistence.Migrations
{
    public partial class AddStoredResponseBodyMetadata : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Keep the old text columns for existing delivery history.
            migrationBuilder.AddColumn<long>(
                name: "LastResponseBodySizeBytes",
                table: "WebhookTasks",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastResponseBodyStorageKey",
                table: "WebhookTasks",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ResponseBodySizeBytes",
                table: "WebhookDeliveryAttempts",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResponseBodyStorageKey",
                table: "WebhookDeliveryAttempts",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastResponseBodySizeBytes",
                table: "WebhookTasks");

            migrationBuilder.DropColumn(
                name: "LastResponseBodyStorageKey",
                table: "WebhookTasks");

            migrationBuilder.DropColumn(
                name: "ResponseBodySizeBytes",
                table: "WebhookDeliveryAttempts");

            migrationBuilder.DropColumn(
                name: "ResponseBodyStorageKey",
                table: "WebhookDeliveryAttempts");
        }
    }
}
