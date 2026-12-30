using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class Tags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_CategorizationRules_SetsSomething",
                table: "CategorizationRules");

            migrationBuilder.AddColumn<Guid[]>(
                name: "TagIds",
                table: "TransactionLines",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<Guid[]>(
                name: "TagIds",
                table: "CategorizationRules",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.CreateTable(
                name: "Tags",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Color = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tags", x => x.Id);
                    table.CheckConstraint("CK_Tags_Color", "\"Color\" BETWEEN 1 AND 16");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_CategorizationRules_SetsSomething",
                table: "CategorizationRules",
                sql: "\"CategoryId\" IS NOT NULL OR \"PayeeId\" IS NOT NULL OR \"Ignore\" <> 'None' OR cardinality(\"TagIds\") > 0");

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX "IX_Tags_Name" ON "Tags" (lower("Name")) WHERE "DeletedAt" IS NULL;
                """);

            migrationBuilder.Sql("""
                DROP VIEW "ReportLines";
                CREATE VIEW "ReportLines" AS
                SELECT t."Id" AS "TransactionId",
                       t."AccountId",
                       t."PayeeId",
                       t."Ignored" AS "IgnoredFrom",
                       t."IsPending",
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
                       a."BankBalance" AS "AccountBankBalance",
                       ARRAY(SELECT u."Id" FROM unnest(l."TagIds") WITH ORDINALITY AS u("Id", "Position")
                               JOIN "Tags" g ON g."Id" = u."Id" AND g."DeletedAt" IS NULL ORDER BY u."Position") AS "TagIds"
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
            // The view goes back first, since it reads the columns dropped below
            migrationBuilder.Sql("""
                DROP VIEW "ReportLines";
                CREATE VIEW "ReportLines" AS
                SELECT t."Id" AS "TransactionId",
                       t."AccountId",
                       t."PayeeId",
                       t."Ignored" AS "IgnoredFrom",
                       t."IsPending",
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

            migrationBuilder.DropTable(
                name: "Tags");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CategorizationRules_SetsSomething",
                table: "CategorizationRules");

            migrationBuilder.DropColumn(
                name: "TagIds",
                table: "TransactionLines");

            migrationBuilder.DropColumn(
                name: "TagIds",
                table: "CategorizationRules");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CategorizationRules_SetsSomething",
                table: "CategorizationRules",
                sql: "\"CategoryId\" IS NOT NULL OR \"PayeeId\" IS NOT NULL OR \"Ignore\" <> 'None'");
        }
    }
}
