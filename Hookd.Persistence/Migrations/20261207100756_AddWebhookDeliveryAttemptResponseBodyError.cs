using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hookd.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWebhookDeliveryAttemptResponseBodyError : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ResponseBodyError",
                table: "WebhookDeliveryAttempts",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ResponseBodyError",
                table: "WebhookDeliveryAttempts");
        }
    }
}
