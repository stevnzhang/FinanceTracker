using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class WaitingImports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsWaiting",
                table: "Transactions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Imports waiting for review count in no report
            migrationBuilder.Sql("""
                CREATE OR REPLACE VIEW "ReportLines" AS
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
                       a."Class" AS "AccountClass"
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
                CREATE OR REPLACE VIEW "ReportLines" AS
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
                       a."Class" AS "AccountClass"
                  FROM "TransactionLines" l
                  JOIN "Transactions" t ON t."Id" = l."TransactionId"
                  JOIN "Accounts" a ON a."Id" = t."AccountId"
                  LEFT JOIN "Categories" c ON c."Id" = l."CategoryId"
                  LEFT JOIN "Accounts" ta ON ta."Id" = t."TransferAccountId"
                 WHERE l."DeletedAt" IS NULL AND t."DeletedAt" IS NULL;
                """);

            migrationBuilder.DropColumn(
                name: "IsWaiting",
                table: "Transactions");
        }
    }
}
