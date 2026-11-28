using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hookd.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWebhookTaskWorkerId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "WorkerId",
                table: "WebhookTasks",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WorkerId",
                table: "WebhookTasks");
        }
    }
}
