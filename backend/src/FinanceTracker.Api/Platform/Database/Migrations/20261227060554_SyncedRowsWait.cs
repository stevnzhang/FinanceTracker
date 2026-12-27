using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class SyncedRowsWait : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NeedsReview",
                table: "ImportRecords");

            migrationBuilder.AddColumn<string>(
                name: "MerchantName",
                table: "ImportRecords",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MerchantName",
                table: "ImportRecords");

            migrationBuilder.AddColumn<bool>(
                name: "NeedsReview",
                table: "ImportRecords",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
