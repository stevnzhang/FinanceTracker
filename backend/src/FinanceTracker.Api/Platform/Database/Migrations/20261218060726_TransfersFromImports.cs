using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class TransfersFromImports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TransferAccountId",
                table: "Payees",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payees_TransferAccountId",
                table: "Payees",
                column: "TransferAccountId");

            migrationBuilder.AddForeignKey(
                name: "FK_Payees_Accounts_TransferAccountId",
                table: "Payees",
                column: "TransferAccountId",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payees_Accounts_TransferAccountId",
                table: "Payees");

            migrationBuilder.DropIndex(
                name: "IX_Payees_TransferAccountId",
                table: "Payees");

            migrationBuilder.DropColumn(
                name: "TransferAccountId",
                table: "Payees");
        }
    }
}
