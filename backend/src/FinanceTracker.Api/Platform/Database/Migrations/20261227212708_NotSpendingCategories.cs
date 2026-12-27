using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class NotSpendingCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Categories_BuiltInKinds",
                table: "Categories");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Categories_BuiltInKinds",
                table: "Categories",
                sql: "CASE WHEN \"Role\" IS NULL THEN \"Kind\" <> 'Equity' ELSE \"Kind\" IN ('Transfer', 'Equity') END");

            // Transfers whose other account isn't known, and categories the owner has no use for
            migrationBuilder.Sql("""
                INSERT INTO "Categories" ("Id", "Name", "Icon", "Kind", "IsFixed", "CreatedAt", "UpdatedAt")
                SELECT gen_random_uuid(), n.name, n.icon, 'Transfer', false, now(), now()
                  FROM (VALUES ('Credit card payment', 'card'), ('Internal transfer', 'transfer')) AS n(name, icon)
                 WHERE NOT EXISTS (SELECT 1 FROM "Categories" c WHERE lower(c."Name") = lower(n.name) AND c."DeletedAt" IS NULL);
                UPDATE "Categories" c SET "ArchivedAt" = now(), "UpdatedAt" = now()
                 WHERE c."Name" IN ('Personal care', 'Education', 'Taxes', 'Entertainment') AND c."ArchivedAt" IS NULL AND c."DeletedAt" IS NULL
                   AND NOT EXISTS (SELECT 1 FROM "TransactionLines" l WHERE l."CategoryId" = c."Id" AND l."DeletedAt" IS NULL)
                   AND NOT EXISTS (SELECT 1 FROM "Payees" p WHERE p."DefaultCategoryId" = c."Id" AND p."DeletedAt" IS NULL);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "TransactionLines" SET "CategoryId" = (SELECT "Id" FROM "Categories" WHERE "Role" = 'Transfer')
                 WHERE "CategoryId" IN (SELECT "Id" FROM "Categories" WHERE "Kind" = 'Transfer' AND "Role" IS NULL);
                UPDATE "Payees" SET "DefaultCategoryId" = NULL
                 WHERE "DefaultCategoryId" IN (SELECT "Id" FROM "Categories" WHERE "Kind" = 'Transfer' AND "Role" IS NULL);
                DELETE FROM "Categories" WHERE "Kind" = 'Transfer' AND "Role" IS NULL;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_Categories_BuiltInKinds",
                table: "Categories");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Categories_BuiltInKinds",
                table: "Categories",
                sql: "(\"Role\" IS NULL) = (\"Kind\" IN ('Income', 'Expense'))");
        }
    }
}
