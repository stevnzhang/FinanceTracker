using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class BankIsTruth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportRecords_BankChange",
                table: "ImportRecords");

            // A removed charge no longer asks
            migrationBuilder.Sql("""UPDATE "ImportRecords" SET "BankChange" = NULL WHERE "BankChange" = 'Removed';""");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportRecords_BankChange",
                table: "ImportRecords",
                sql: "\"BankChange\" IS NULL OR \"BankChange\" IN ('Amount')");

            migrationBuilder.AddColumn<string>(
                name: "BankName",
                table: "Transactions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BankBalance",
                table: "Accounts",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            // Charges already synced are the bank's too
            migrationBuilder.Sql("""
                UPDATE "Transactions" t SET "BankName" = left(r."CleanedDescription", 100)
                  FROM "ImportRecords" r JOIN "ImportBatches" b ON b."Id" = r."BatchId"
                 WHERE r."TransactionId" = t."Id" AND r."ExternalId" IS NOT NULL AND b."UndoneAt" IS NULL;
                UPDATE "Accounts" a SET "BankBalance" = k."BankBalance"
                  FROM "BankAccounts" k WHERE k."AccountId" = a."Id" AND k."DeletedAt" IS NULL;
                """);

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

            // Categories banks send that had no place yet
            migrationBuilder.Sql("""
                INSERT INTO "Categories" ("Id", "Name", "Icon", "Kind", "IsFixed", "CreatedAt", "UpdatedAt")
                SELECT gen_random_uuid(), n.name, n.icon, 'Expense', n.fixed, now(), now()
                  FROM (VALUES ('Utilities', 'bolt', true), ('Home', 'tools', false), ('Personal care', 'scissors', false),
                               ('Education', 'book', false), ('Donations', 'donation', false), ('Taxes', 'government', false)) AS n(name, icon, fixed)
                 WHERE NOT EXISTS (SELECT 1 FROM "Categories" c WHERE lower(c."Name") = lower(n.name) AND c."DeletedAt" IS NULL);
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
                       a."Class" AS "AccountClass"
                  FROM "TransactionLines" l
                  JOIN "Transactions" t ON t."Id" = l."TransactionId"
                  JOIN "Accounts" a ON a."Id" = t."AccountId"
                  LEFT JOIN "Categories" c ON c."Id" = l."CategoryId"
                  LEFT JOIN "Accounts" ta ON ta."Id" = t."TransferAccountId"
                 WHERE l."DeletedAt" IS NULL AND t."DeletedAt" IS NULL AND NOT t."IsWaiting";
                """);

            migrationBuilder.DropColumn(
                name: "BankName",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "BankBalance",
                table: "Accounts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportRecords_BankChange",
                table: "ImportRecords");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportRecords_BankChange",
                table: "ImportRecords",
                sql: "\"BankChange\" IS NULL OR \"BankChange\" IN ('Removed', 'Amount')");
        }
    }
}
