using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IntegrationAssistant.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRetryCountToSyncJobResult : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RetryCount",
                table: "SyncJobResults",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RetryCount",
                table: "SyncJobResults");
        }
    }
}
