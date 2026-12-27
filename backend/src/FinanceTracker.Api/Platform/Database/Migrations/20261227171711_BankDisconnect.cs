using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class BankDisconnect : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BankConnections_PlaidItemId",
                table: "BankConnections");

            migrationBuilder.DropIndex(
                name: "IX_BankAccounts_PlaidAccountId",
                table: "BankAccounts");

            migrationBuilder.CreateIndex(
                name: "IX_BankConnections_PlaidItemId",
                table: "BankConnections",
                column: "PlaidItemId",
                unique: true,
                filter: "\"DeletedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccounts_PlaidAccountId",
                table: "BankAccounts",
                column: "PlaidAccountId",
                unique: true,
                filter: "\"DeletedAt\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BankConnections_PlaidItemId",
                table: "BankConnections");

            migrationBuilder.DropIndex(
                name: "IX_BankAccounts_PlaidAccountId",
                table: "BankAccounts");

            migrationBuilder.CreateIndex(
                name: "IX_BankConnections_PlaidItemId",
                table: "BankConnections",
                column: "PlaidItemId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankAccounts_PlaidAccountId",
                table: "BankAccounts",
                column: "PlaidAccountId",
                unique: true);
        }
    }
}
