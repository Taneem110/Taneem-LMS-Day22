using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LeaveManagement.Shared.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOutboxIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_infra_outbox_ProcessedAt",
                table: "infra_outbox",
                column: "ProcessedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_infra_outbox_ProcessedAt",
                table: "infra_outbox");
        }
    }
}
