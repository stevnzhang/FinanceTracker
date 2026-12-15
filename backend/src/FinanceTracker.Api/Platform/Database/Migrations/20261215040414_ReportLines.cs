using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class ReportLines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // One row per live line, which every report reads so they all count the same rows; a line with no category counts as spending
            migrationBuilder.Sql("""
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
                       coalesce(ta."CountsAsSaving", false) AS "TransferAccountCountsAsSaving"
                  FROM "TransactionLines" l
                  JOIN "Transactions" t ON t."Id" = l."TransactionId"
                  JOIN "Accounts" a ON a."Id" = t."AccountId"
                  LEFT JOIN "Categories" c ON c."Id" = l."CategoryId"
                  LEFT JOIN "Accounts" ta ON ta."Id" = t."TransferAccountId"
                 WHERE l."DeletedAt" IS NULL AND t."DeletedAt" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP VIEW "ReportLines";""");
        }
    }
}
