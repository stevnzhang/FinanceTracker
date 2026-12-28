using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class IgnoredCharges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Ignored",
                table: "Transactions",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_Ignored",
                table: "Transactions",
                sql: "\"Ignored\" IN ('None', 'Budget', 'Everything')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_TransferNotIgnored",
                table: "Transactions",
                sql: "\"TransferGroupId\" IS NULL OR \"Ignored\" = 'None'");

            migrationBuilder.Sql("""
                DROP VIEW "ReportLines";
                CREATE VIEW "ReportLines" AS
                SELECT t."Id" AS "TransactionId",
                       t."AccountId",
                       t."PayeeId",
                       t."Ignored" AS "IgnoredFrom",
                       t."Date",
                       t."DayOrder",
                       t."TransferGroupId",
                       t."TransferAccountId",
                       l."CategoryId",
                       coalesce(c."Kind", 'Expense') AS "Kind",
                       coalesce(c."IsFixed", false) AS "IsFixed",
                       l."Amount",
                       a."CountsAsSaving" AS "AccountCountsAsSaving",
                       coalesce(ta."CountsAsSaving", false) AS "TransferAccountCountsAsSaving",
                       a."Class" AS "AccountClass",
                       a."BankBalance" AS "AccountBankBalance"
                  FROM "TransactionLines" l
                  JOIN "Transactions" t ON t."Id" = l."TransactionId"
                  JOIN "Accounts" a ON a."Id" = t."AccountId"
                  LEFT JOIN "Categories" c ON c."Id" = l."CategoryId"
                  LEFT JOIN "Accounts" ta ON ta."Id" = t."TransferAccountId"
                 WHERE l."DeletedAt" IS NULL AND t."DeletedAt" IS NULL AND NOT t."IsWaiting";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP VIEW "ReportLines";
                CREATE VIEW "ReportLines" AS
                SELECT t."Id" AS "TransactionId",
                       t."AccountId",
                       t."Date",
                       t."DayOrder",
                       t."TransferGroupId",
                       t."TransferAccountId",
                       l."CategoryId",
                       coalesce(c."Kind", 'Expense') AS "Kind",
                       coalesce(c."IsFixed", false) AS "IsFixed",
                       l."Amount",
                       a."CountsAsSaving" AS "AccountCountsAsSaving",
                       coalesce(ta."CountsAsSaving", false) AS "TransferAccountCountsAsSaving",
                       a."Class" AS "AccountClass",
                       a."BankBalance" AS "AccountBankBalance"
                  FROM "TransactionLines" l
                  JOIN "Transactions" t ON t."Id" = l."TransactionId"
                  JOIN "Accounts" a ON a."Id" = t."AccountId"
                  LEFT JOIN "Categories" c ON c."Id" = l."CategoryId"
                  LEFT JOIN "Accounts" ta ON ta."Id" = t."TransferAccountId"
                 WHERE l."DeletedAt" IS NULL AND t."DeletedAt" IS NULL AND NOT t."IsWaiting";
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Ignored",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_TransferNotIgnored",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "Ignored",
                table: "Transactions");
        }
    }
}
