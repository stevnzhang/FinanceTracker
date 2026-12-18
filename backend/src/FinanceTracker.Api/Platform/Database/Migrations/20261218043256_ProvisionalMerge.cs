using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class ProvisionalMerge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportRecords_Outcome",
                table: "ImportRecords");

            migrationBuilder.AddColumn<bool>(
                name: "FromBank",
                table: "Transactions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "KeptSeparate",
                table: "ImportRecords",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "PreviousAmount",
                table: "ImportRecords",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PreviousDate",
                table: "ImportRecords",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WaitingTransactionId",
                table: "ImportRecords",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportRecords_Outcome",
                table: "ImportRecords",
                sql: "\"Outcome\" IN ('Added', 'PossibleDuplicate', 'AlreadyImported', 'Merged')");

            // Every transaction an import made already has its bank record
            migrationBuilder.Sql("""
                UPDATE "Transactions" SET "FromBank" = true
                 WHERE "IsWaiting" OR "Id" IN (SELECT "TransactionId" FROM "ImportRecords" WHERE "TransactionId" IS NOT NULL);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportRecords_Outcome",
                table: "ImportRecords");

            migrationBuilder.DropColumn(
                name: "FromBank",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "KeptSeparate",
                table: "ImportRecords");

            migrationBuilder.DropColumn(
                name: "PreviousAmount",
                table: "ImportRecords");

            migrationBuilder.DropColumn(
                name: "PreviousDate",
                table: "ImportRecords");

            migrationBuilder.DropColumn(
                name: "WaitingTransactionId",
                table: "ImportRecords");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportRecords_Outcome",
                table: "ImportRecords",
                sql: "\"Outcome\" IN ('Added', 'PossibleDuplicate', 'AlreadyImported')");
        }
    }
}
