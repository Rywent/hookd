using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hookd.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWebhookTaskDeliveryTimeout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeSpan>(
                name: "DeliveryTimeout",
                table: "WebhookTasks",
                type: "interval",
                nullable: false,
                defaultValue: TimeSpan.FromSeconds(30));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeliveryTimeout",
                table: "WebhookTasks");
        }
    }
}
